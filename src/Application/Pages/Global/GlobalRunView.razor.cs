using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Serilog;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.Global;

public class GlobalRunViewComponent : AppStateComponent
{
    [Inject]
    protected IWorkflowOrchestrator Orchestrator { get; set; } = default!;

    [Inject]
    protected TimeProvider Clock { get; set; } = default!;

    [Parameter, EditorRequired] public GlobalLoadingProgress Run { get; set; } = default!;

    protected GlobalRunWording Wording => GlobalRunWording.Of(AppState.Services);

    protected const string SummarizedHint = "Chats that got a new summary in this run.";

    protected string SkippedHint => $"Chats whose stored summary was still current — nothing was {Wording.Got} or recomputed.";

    protected const string EmptyHint = GlobalRunLabels.EmptyChatHint;

    protected const string RemovedHint =
        "Chats that are no longer in your chat list and whose messages are not kept on this computer: nothing is left to summarize them from, " +
        "so Global counts them no more.";

    [Parameter]
    public int? AutoOpenSecondsLeft { get; set; }

    [Parameter]
    public bool OpenStatisticsWhenDone { get; set; }

    [Parameter]
    public EventCallback<bool> OpenStatisticsWhenDoneChanged { get; set; }

    [Parameter]
    public EventCallback OnStopAutoOpen { get; set; }

    [Parameter]
    public EventCallback OnBackToSelection { get; set; }

    [Parameter]
    public EventCallback<IReadOnlyList<GlobalChatSelection>> OnStartRun { get; set; }

    // The page re-renders the view with every notice of the run.
    protected override StateTopic SubscribedTopics => StateTopic.None;

    protected bool IsRunningView => Run.IsRunning;

    /// <summary>Why a run stopped short with no one asking; null while it runs and for any other end.</summary>
    protected string? SessionEndedReason => !IsRunningView && AppState.Services.SessionEnded
        ? LoadFailureReason.SessionEnded(AppState.Services.MessengerName)
        : null;

    protected void Stop() => Orchestrator.CancelGlobalLoading(AppState);

    protected string RetryFailedLabel => $"Retry {NumberFormat.Quantity(Run.FailedCount, "failed chat")}";

    protected static IReadOnlyList<GlobalRunChatStatus> FailedOf(IEnumerable<GlobalRunChatStatus> chats) =>
        [.. chats.Where(status => status.State == GlobalRunChatState.Failed)];

    protected sealed record ToldChatsGroup(GlobalRunChatState State, string Header, IReadOnlyList<GlobalRunChatStatus> Chats)
    {
        public string Key => State.ToString();
    }

    /// <summary>The chats whose end takes a reason, each named with it: those removed from Global, then those that failed.</summary>
    protected static IEnumerable<ToldChatsGroup> ToldChats(IReadOnlyList<GlobalRunChatStatus> chats)
    {
        if (chats.Where(status => status.State == GlobalRunChatState.Removed).ToList() is { Count: > 0 } removed)
            yield return new(GlobalRunChatState.Removed, $"{NumberFormat.Quantity(removed.Count, "chat")} {(removed.Count == 1 ? "was" : "were")} removed from Global", removed);

        if (FailedOf(chats) is { Count: > 0 } failed)
            yield return new(GlobalRunChatState.Failed, $"{NumberFormat.Quantity(failed.Count, "chat")} could not be summarized", failed);
    }

    private const int RecentlyFinishedLength = 10;

    protected IReadOnlyList<GlobalRunChatStatus> RecentlyFinished => Run.SnapshotRecentlyFinished(RecentlyFinishedLength);

    protected string RunScopeLabel => Run.Selections.Select(selection => selection.Kind).Distinct().ToList() switch
    {
        [ConversationKind.Private] => ConversationLists.PrivateChats.Title,
        [ConversationKind.Group] => ConversationLists.Groups.Title,
        _ => "Private chats and groups",
    };

    protected string RunSubtitle
    {
        get
        {
            var scope = $"{RunScopeLabel} · {NumberFormat.Quantity(Run.TotalChats, "chat")}";
            // A stop is the user's own act, so no notification comes of it.
            if (Run.IsStopping)
                return scope;
            if (IsRunningView)
                return $"{scope} · you can leave this page — a notification comes when it finishes";

            return $"{scope} · {(Run.WasCancelled ? "stopped after" : "finished in")} {Run.Elapsed.FormatElapsed()}";
        }
    }

    protected string RingCaption
    {
        get
        {
            if (!IsRunningView)
                return $"{(Run.WasCancelled ? "stopped after" : "done in")} {Run.Elapsed.FormatElapsed()}";

            return !Run.IsStopping && Run.EstimatedTimeLeft is { } timeLeft
                ? $"{timeLeft.FormatEstimate()} left"
                : $"{Run.Elapsed.FormatElapsed()} elapsed";
        }
    }

    protected bool ShowsLoadingAnimation => AppState.Settings.HasFlag(UserSettings.ShowLoadingExtras);

    // A run that lost a chat finished but is not complete; the toast says the same.
    protected string Heading =>
        Run.IsStopping ? "Stopping…"
        : IsRunningView ? "Summarizing your chats…"
        : Run.WasCancelled ? "Run stopped"
        : Run.HasFailures ? "Global summary finished"
        : "Global summary complete";

    protected const int RingSizePx = 208;

    // The chat tiles and their legend take the ring's own colors, so a finished run reads the same in both; the
    // animation beside the ring is as tall as the ring.
    protected static string CssTokens { get; } = string.Create(
        CultureInfo.InvariantCulture,
        $"--global-run-done: {GlobalRunColors.Done}; --global-run-failed: {GlobalRunColors.Failed}; --global-run-skipped: {GlobalRunColors.Skipped}; --global-run-empty: {GlobalRunColors.Empty}; --global-run-removed: {GlobalRunColors.Removed}; --global-run-ring-size: {RingSizePx}px;");

    protected string RingColor =>
        IsRunningView || Run.WasCancelled ? GlobalRunColors.InProgress
        : Run.HasFailures ? GlobalRunColors.Failed
        : GlobalRunColors.Done;

    // A round cap leaves a notch in a full ring and a dot on an empty one, which a finished or stopped run can be.
    protected ProgressStrokeLinecap RingLinecap => IsRunningView ? ProgressStrokeLinecap.Round : ProgressStrokeLinecap.Square;

    protected string? CurrentChatCountLabel
    {
        get
        {
            if (Run.CurrentExpectedChunks == 0)
                return null;

            var percent = $"{(int)Run.CurrentChatPercent}%";
            return Run.CurrentChatWeight > 1
                ? $"{NumberFormat.Integer(Run.CurrentChatLoadedMessages)} / {NumberFormat.Integer(Run.CurrentChatWeight)} messages · {percent}"
                : percent;
        }
    }

    /// <summary>Takes the place of the current chat's stage, or stands under the next chat being prepared, while the
    /// messenger's pause lasts.</summary>
    protected string? WaitLine => ShownWait?.Sentence(Clock.GetUtcNow());

    // A stop ends the pause, so its countdown would promise a run that does not go on.
    private ProviderWait? ShownWait => Run.IsStopping ? null : Run.CurrentWait;

    protected string CurrentStageLine => WaitLine ?? GlobalRunLabels.StageLabel(Run.CurrentStage, Wording.Downloads);

    private CountdownTicker? _waitCountdown;

    // Only while the messenger's pause lasts: the page draws the view anew with every other notice of the run.
    private void KeepWaitCountdown()
    {
        var waiting = IsRunningView && ShownWait is not null;
        if (waiting)
            _waitCountdown ??= new CountdownTicker(Clock, StateHasChangedSafeAsync);

        _waitCountdown?.Keep(waiting);
    }

    public override void Dispose()
    {
        _waitCountdown?.Dispose();
        base.Dispose();
    }

    protected string NowGifClass(GlobalRunChat? current) =>
        current is not null && Run.CurrentStage == GlobalChatStage.Summarizing
            ? "global-run-now-gif"
            : "global-run-now-gif global-run-now-gif-idle";

    /// <summary>Read off the conversation lists by id, so a photo that resolves mid-run still lands.</summary>
    protected string? PhotoOf(GlobalRunChat chat)
    {
        var id = chat.Selection.Id.Id;
        return chat.Selection.Kind == ConversationKind.Group
            ? AppState.Chats.FirstOrDefault(group => group.Id == id)?.Photo?.PhotoSrc
            : AppState.Dialogs.FirstOrDefault(dialog => dialog.Id.Id == id)?.Recipient?.Photo?.PhotoSrc;
    }

    protected bool IsSavedMessages(GlobalRunChat chat) =>
        chat.Selection.Kind == ConversationKind.Private && SavedMessages.Is(chat.Selection.Id.Id, AppState.OwnerUserId);

    protected static string AvatarIconOf(GlobalRunChat chat) =>
        (chat.Selection.Kind == ConversationKind.Group ? ConversationLists.Groups : ConversationLists.PrivateChats).AvatarIcon;

    protected static string MessagesOf(GlobalRunChat chat) =>
        chat.PeopleMessagesCount is { } messages ? NumberFormat.Quantity(messages, "message") : Placeholder.Missing;

    protected sealed record TileLegendEntry(GlobalRunChatState State, string Label, int Count);

    private static readonly GlobalRunChatState[] TileLegendOrder =
    [
        GlobalRunChatState.Summarized,
        GlobalRunChatState.Skipped,
        GlobalRunChatState.Current,
        GlobalRunChatState.Queued,
        GlobalRunChatState.Empty,
        GlobalRunChatState.Removed,
        GlobalRunChatState.Failed,
    ];

    /// <summary>"Removed" is named only by a run that removed a chat: hardly any does.</summary>
    protected static IReadOnlyList<TileLegendEntry> TileLegend(IReadOnlyList<GlobalRunChatStatus> chats) =>
        [.. TileLegendOrder
            .Select(state => new TileLegendEntry(state, GlobalRunLabels.StateLabel(state), chats.Count(chat => chat.State == state)))
            .Where(entry => entry.State != GlobalRunChatState.Removed || entry.Count > 0)];

    /// <summary>Everything already summarized skips instantly, so this picks up where the stopped run left off.</summary>
    protected Task ResumeAsync() => OnStartRun.InvokeAsync(Run.Selections);

    protected async Task RetryFailedAsync()
    {
        var failed = FailedOf(Run.SnapshotChats()).Select(status => status.Chat.Selection).ToList();
        if (failed.Count == 0)
            return;

        await OnStartRun.InvokeAsync(failed);
    }

    protected void GoToStatistics() => Navigation.NavigateTo(AppRoutes.GlobalStatisticsAfterRun(Run));

    /// <summary>A chat out of the lists opens no page.</summary>
    protected bool IsListed(GlobalRunChat chat) =>
        AppState.FindConversation(chat.Selection.Kind, chat.Selection.Id.Id) is not null;

    /// <summary>Groups open through the dialogs' route, as from their list.</summary>
    protected static string ChatRoute(GlobalRunChat chat) => AppRoutes.DialogLoading(chat.Selection.Id.Id);

    private GlobalLoadingProgress? _keptChatsReadFor;
    private int _keptChats;

    /// <summary>Only a finished run that downloaded into the cache keeps a promise worth making.</summary>
    protected bool TellsKeptChats =>
        !IsRunningView && !Run.WasCancelled && Wording.Downloads && AppState.Caches(UserSettings.CacheMessages);

    protected string? KeptChatsText => TellsKeptChats ? KeptChatsLine(_keptChats) : null;

    internal static string? KeptChatsLine(int keptChats) => keptChats switch
    {
        <= 0 => null,
        1 => "1 chat is kept on this computer — it now opens without downloading again.",
        _ => $"{NumberFormat.Quantity(keptChats, "chat")} are kept on this computer — each now opens without downloading again.",
    };

    /// <summary>Counts what the cache of the current schema holds, not the chats selected: a cache of another schema is
    /// dropped on opening, and a failed chat may hold only a part.</summary>
    internal static int KeptChatsOf(
        IEnumerable<GlobalRunChatStatus> chats, IReadOnlyDictionary<ConversationKind, IReadOnlySet<string>> cachedIds) =>
        chats.Count(status => status.State != GlobalRunChatState.Failed
            && cachedIds.TryGetValue(status.Chat.Selection.Kind, out var ids) && ids.Contains(status.Chat.Selection.Id.Id));

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (!IsPrerendering)
            KeepWaitCountdown();

        if (!TellsKeptChats || ReferenceEquals(_keptChatsReadFor, Run))
            return;

        _keptChatsReadFor = Run;
        _keptChats = 0;
        _ = ReadKeptChatsAsync(Run);
    }

    private async Task ReadKeptChatsAsync(GlobalLoadingProgress run)
    {
        if (AppState.Services.CacheService is not { } cache)
            return;

        try
        {
            // The line promises that a chat opens, and one out of the lists cannot.
            var chats = run.SnapshotChats().Where(status => IsListed(status.Chat)).ToList();
            ConversationKind[] kinds = [.. chats.Select(status => status.Chat.Selection.Kind).Distinct()];
            var cachedIds = await Task.Run(() => CachedManifests.ReadIdsOfEachAsync(cache, kinds));
            if (!ReferenceEquals(_keptChatsReadFor, run))
                return;

            _keptChats = KeptChatsOf(chats, cachedIds);
            await StateHasChangedSafeAsync();
        }
        catch (Exception ex)
        {
            // The line is a hint; without it the page says everything else.
            Log.Warning(ex, "Failed to read the kept chats of a finished Global run");
        }
    }
}
