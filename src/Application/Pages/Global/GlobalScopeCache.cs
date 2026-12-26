using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

using System.Collections.ObjectModel;
using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.Global;

/// <summary>Built from the persisted summaries only; no messages are ever loaded here.</summary>
public sealed class GlobalScopeCache(
    IGlobalSummaryStore summaryStore,
    IGlobalChatSelectionStore selectionStore,
    ScopedAppState appState)
{
    private sealed record MergedScope(
        string Signature, GlobalAnalysisResult Result, DateTime? CoverageAsOfUtc, IReadOnlyDictionary<string, string> ChatNames);

    private readonly Dictionary<DialogKind, IReadOnlyList<StoredChatSummary>> _storedByScope = [];
    private readonly Dictionary<DialogKind, MergedScope> _mergedByScope = [];
    private readonly Dictionary<DialogKind, GlobalFreshness> _freshnessByScope = [];
    private readonly HashSet<DialogKind> _failedScopes = [];
    private readonly HashSet<DialogKind> _currentScopes = [];
    private bool _lastRunWasRunning;

    public bool IsLoaded(DialogKind scope) => _mergedByScope.ContainsKey(scope);

    /// <summary>The last read of the scope failed and nothing earlier was read to show instead.</summary>
    public bool HasFailed(DialogKind scope) => !IsLoaded(scope) && _failedScopes.Contains(scope);

    public GlobalAnalysisResult? ResultOf(DialogKind scope) => _mergedByScope.GetValueOrDefault(scope)?.Result;

    /// <summary>False from the end of a run until the scope is read and merged again: the result and the freshness are
    /// until then as of before it.</summary>
    public bool IsCurrent(DialogKind scope) => _currentScopes.Contains(scope);

    /// <summary>When the scope's newest summary was written.</summary>
    public DateTime? CoverageAsOfUtcOf(DialogKind scope) => _mergedByScope.GetValueOrDefault(scope)?.CoverageAsOfUtc;

    public GlobalFreshness FreshnessOf(DialogKind scope) => _freshnessByScope.GetValueOrDefault(scope, GlobalFreshness.Empty);

    public IReadOnlyDictionary<string, string> ChatNamesOf(DialogKind scope) =>
        _mergedByScope.GetValueOrDefault(scope)?.ChatNames ?? ReadOnlyDictionary<string, string>.Empty;

    public GlobalPickerInputs? PickerInputs { get; private set; }

    /// <summary>What a first run from this scope summarizes: the scope itself, and the other one while it has no
    /// summaries either. An unread other scope counts as summarized, so the estimate takes in no chat it cannot vouch
    /// for.</summary>
    public IReadOnlyList<DialogKind> FirstRunScopes(DialogKind scope)
    {
        var other = OtherScope(scope);
        return _storedByScope.GetValueOrDefault(other) is { Count: 0 } ? [scope, other] : [scope];
    }

    private static DialogKind OtherScope(DialogKind scope) => scope == DialogKind.Private ? DialogKind.Group : DialogKind.Private;

    public async Task EnsureLoadedAsync(DialogKind scope)
    {
        // The summary store rides the post-auth circuit cache; before MainLayout assigns it every call throws.
        if (appState.Services.CacheService is null)
            return;

        // A run just finished — its writes invalidate every scope's cached read. The merges stay: the open tab keeps its
        // place until the new one is ready, and keeps the old numbers when the read fails.
        var running = appState.GlobalLoading?.IsRunning ?? false;
        if (_lastRunWasRunning && !running)
        {
            _storedByScope.Clear();
            _currentScopes.Clear();
        }
        _lastRunWasRunning = running;

        await LoadScopeAsync(scope).ConfigureAwait(true);
    }

    private async Task LoadScopeAsync(DialogKind kind)
    {
        try
        {
            var stored = await StoredScopeOf(kind).ConfigureAwait(true);

            var options = new GlobalStatisticsOptions
            {
                MinMessagesPerChat = appState.StatisticsSettings.EffectiveGlobalMinMessagesPerChat,
                MinMessagesPerLeague = appState.StatisticsSettings.EffectiveGlobalMinMessagesPerLeague,
            };

            var knownData = GlobalAnalysisResult.KnownDataOf(
                stored.Select(item => item.Summary), appState.Services.KnownData, appState.Services.KnownDataOf(chatData: null));
            var mediaTypes = appState.Services.MediaTypes;
            var listedNames = ListedChatNames.Of(appState);
            var renamed = stored.Select(item => item with { Summary = listedNames.Renamed(item.Summary) }).ToList();
            var signature = BuildSignature(renamed, options, knownData);
            if (_mergedByScope.GetValueOrDefault(kind) is not { } merged || merged.Signature != signature)
            {
                var summaries = renamed.Select(item => item.Summary).ToList();
                var result = await Task.Run(() => new GlobalAnalysisResult(summaries, options, knownData, mediaTypes)).ConfigureAwait(true);
                var coverage = stored.Count > 0 ? stored.Max(item => item.SummarizedAtUtc) : (DateTime?)null;
                _mergedByScope[kind] = new MergedScope(signature, result, coverage, NamesOf(result));
            }

            _freshnessByScope[kind] = FreshnessOf(stored, kind, appState);
            _currentScopes.Add(kind);

            if (stored.Count == 0)
            {
                await StoredScopeOf(OtherScope(kind)).ConfigureAwait(true);
                if (PickerInputs is null && appState.Services.CacheService is { } cache)
                {
                    var cachedMessages = appState.Caches(UserSettings.CacheMessages);
                    PickerInputs = await Task.Run(() => GlobalPickerInputs.ReadAsync(selectionStore, cache, cachedMessages)).ConfigureAwait(true);
                }
            }

            _failedScopes.Remove(kind);
        }
        catch (Exception ex)
        {
            // A failed persisted-state read must not blank the page; keep any prior view and retry on the next signal.
            Log.Warning(ex, "Failed to load global statistics for scope {Scope}", kind);
            _failedScopes.Add(kind);
        }
    }

    // Summaries change only when a run finishes, so any other tick reuses the cached read; the names from the chat list
    // are applied to it anew on each.
    private async Task<IReadOnlyList<StoredChatSummary>> StoredScopeOf(DialogKind kind)
    {
        if (_storedByScope.GetValueOrDefault(kind) is not { } stored)
        {
            stored = await summaryStore.GetAll(kind).ConfigureAwait(true);
            _storedByScope[kind] = stored;
        }

        return stored;
    }

    private static Dictionary<string, string> NamesOf(GlobalAnalysisResult result)
    {
        var names = new GlobalChatNames(result);
        return result.ChatRows.ToDictionary(row => row.Summary.DialogId, names.Of, StringComparer.Ordinal);
    }

    // Must cover every input of the merge, merge-time floors and the names from the chat list included, or a change to
    // one never re-merges.
    private static string BuildSignature(IReadOnlyList<StoredChatSummary> stored, GlobalStatisticsOptions options, SourceData knownData) =>
        string.Create(CultureInfo.InvariantCulture,
            $"floor={options.MinMessagesPerChat}|leagues={options.MinMessagesPerLeague}|data={(int)knownData}|") +
        string.Join('|', stored
            .OrderBy(item => item.Summary.DialogId, StringComparer.Ordinal)
            .Select(item => string.Create(CultureInfo.InvariantCulture,
                $"{item.Summary.DialogId}:{item.SummarizedAtUtc.Ticks}:{item.Summary.Name}")));

    /// <summary>Against the conversation list as it is now and the session's current settings.</summary>
    public static GlobalFreshness FreshnessOf(IReadOnlyList<StoredChatSummary> stored, DialogKind kind, ScopedAppState appState)
    {
        var basis = SummaryBasis.Of(appState.StatisticsSettings.ToConfiguration(), appState.ZoneTimeline.Key);
        return GlobalFreshness.Compute(stored, BuildScoutedLookup(kind, appState), basis, ChatSummaryStaleness.Classify);
    }

    private static IReadOnlyDictionary<string, ScoutedSignal> BuildScoutedLookup(DialogKind kind, ScopedAppState appState)
    {
        var map = new Dictionary<string, ScoutedSignal>(StringComparer.Ordinal);
        if (kind == DialogKind.Private)
        {
            foreach (var dialog in appState.Dialogs)
                if (dialog.Id?.Id is { Length: > 0 } id)
                    map[id] = ScoutedSignal.Of(dialog, appState);
        }
        else
        {
            foreach (var chat in appState.Chats)
                if (!string.IsNullOrEmpty(chat.Id))
                    map[chat.Id] = ScoutedSignal.Of(chat, appState);
        }
        return map;
    }
}
