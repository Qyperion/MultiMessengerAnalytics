using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Shared by the picker and the first-run estimate, so the empty state quotes the picker's figure.</summary>
public sealed record GlobalPickerInputs(
    GlobalChatSelectionState Selection,
    IReadOnlyDictionary<ConversationKind, IReadOnlyDictionary<string, CachedMessagesManifest>> CachedBases)
{
    public static GlobalPickerInputs Defaults =>
        new(new GlobalChatSelectionState(), new Dictionary<ConversationKind, IReadOnlyDictionary<string, CachedMessagesManifest>>());

    /// <summary>Reads synchronously and decrypts every manifest, so callers run this off the circuit.</summary>
    /// <param name="cachedMessages">False when the session keeps no messages in the cache: nothing there counts as
    /// covered.</param>
    public static async Task<GlobalPickerInputs> ReadAsync(IGlobalChatSelectionStore selectionStore, ICacheService cache, bool cachedMessages)
    {
        ArgumentNullException.ThrowIfNull(selectionStore);
        ArgumentNullException.ThrowIfNull(cache);

        var selection = GlobalChatSelectionState.FromOverrides(await selectionStore.Get().ConfigureAwait(false));
        var cachedBases = cachedMessages
            ? await CachedManifests.ReadEachAsync(cache, ConversationKind.Private, ConversationKind.Group).ConfigureAwait(false)
            : new Dictionary<ConversationKind, IReadOnlyDictionary<string, CachedMessagesManifest>>();
        return new GlobalPickerInputs(selection, cachedBases);
    }

    public int CachedCountOf(ConversationKind kind, string? id, int? scoutedCount) =>
        id is not null && CachedBases.TryGetValue(kind, out var cachedBases) && cachedBases.TryGetValue(id, out var cachedBase)
            ? GlobalDownloadVolume.CachedMessages(cachedBase, scoutedCount)
            : 0;

    public IReadOnlyList<GlobalChatPickerRow> RowsFor(
        ScopedAppState appState, ConversationKind kind, Func<string?, ScoutedSignal, GlobalSummaryState> summaryStateOf)
    {
        ArgumentNullException.ThrowIfNull(appState);
        ArgumentNullException.ThrowIfNull(summaryStateOf);

        var excludeBots = appState.StatisticsSettings.GlobalExcludeBots;
        return kind switch
        {
            ConversationKind.Private => [.. appState.Dialogs.Select(dialog => GlobalChatPickerRow.Of(
                dialog,
                appState.OwnerUserId,
                appState.Services.ServiceAccountIds,
                excludeBots,
                summaryStateOf(dialog.Id?.Id, ScoutedSignal.Of(dialog, appState)),
                CachedCountOf(ConversationKind.Private, dialog.Id?.Id, dialog.MessagesCount),
                appState.Services.OwnChatName))],
            ConversationKind.Group => [.. appState.Chats.Select(chat => GlobalChatPickerRow.Of(
                chat,
                excludeBots,
                summaryStateOf(chat.Id, ScoutedSignal.Of(chat, appState)),
                CachedCountOf(ConversationKind.Group, chat.Id, chat.MessagesCount)))],
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Global statistics covers private chats and groups only."),
        };
    }

    /// <param name="stillCounting">Whether a row without a count may still get one
    /// (<see cref="ScopedAppState.IsCountingMessages"/>): the estimate then waits for it, and afterwards goes on without.</param>
    public static GlobalDownloadEstimate? EstimateOnceCounted(
        IReadOnlyCollection<GlobalChatPickerRow> rows, GlobalRunWording wording, bool stillCounting)
    {
        ArgumentNullException.ThrowIfNull(rows);

        return stillCounting && rows.Any(row => row.ScoutedMessagesCount is null) ? null : GlobalDownloadEstimate.For(rows, wording);
    }
}
