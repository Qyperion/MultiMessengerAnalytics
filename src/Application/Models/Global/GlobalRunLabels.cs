using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Models.Global;

public static class GlobalRunLabels
{
    public const string StartFailed = "Could not start the Global summary. Please try again.";

    /// <summary>Why a chat whose list shows messages can still be empty: the list counts service lines too.</summary>
    public const string EmptyChatHint =
        "A chat whose messages are all service lines — joins, renames and the like — which no statistics count, so " +
        "there is nothing to summarize. Runs skip it until the chat list shows something newer.";

    /// <param name="downloads">False when the messages are already on this computer, as an import's are.</param>
    public static string StageLabel(GlobalChatStage stage, bool downloads) => stage switch
    {
        GlobalChatStage.Downloading or GlobalChatStage.LoadingCache when !downloads => "Reading messages, then summarizing",
        GlobalChatStage.DownloadingNew when !downloads => "Reading new messages, then summarizing",
        GlobalChatStage.Downloading => "Downloading messages, then summarizing",
        GlobalChatStage.LoadingCache => "Loading messages, then summarizing",
        GlobalChatStage.DownloadingNew => "Downloading new messages, then summarizing",
        GlobalChatStage.Summarizing => "Summarizing…",
        _ => "Preparing…",
    };

    public static string StateLabel(GlobalRunChatState state) => state switch
    {
        GlobalRunChatState.Summarized => "summarized",
        GlobalRunChatState.Skipped => "already up to date",
        GlobalRunChatState.Current => "now",
        GlobalRunChatState.Queued => "queued",
        GlobalRunChatState.Empty => "empty",
        GlobalRunChatState.Removed => "removed",
        GlobalRunChatState.Failed => "failed",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };

    /// <summary>How a finished run's chats ended. A state no chat ended in is left out, but "summarized" is always said.</summary>
    public static string Outcome(GlobalLoadingProgress run)
    {
        (GlobalRunChatState State, int Count)[] counts =
        [
            (GlobalRunChatState.Summarized, run.SummarizedCount),
            (GlobalRunChatState.Skipped, run.SkippedCount),
            (GlobalRunChatState.Empty, run.EmptyCount),
            (GlobalRunChatState.Removed, run.RemovedCount),
            (GlobalRunChatState.Failed, run.FailedCount),
        ];

        return string.Join(" · ", counts
            .Where(count => count.State == GlobalRunChatState.Summarized || count.Count > 0)
            .Select(count => $"{NumberFormat.Integer(count.Count)} {StateLabel(count.State)}")) + ".";
    }

    public static string TileClass(GlobalRunChatState state) => "global-run-tile global-run-tile-" + state.ToString().ToLowerInvariant();

    public static string TileTitle(GlobalRunChatStatus status)
    {
        var title = status.Chat.PeopleMessagesCount is { } messages
            ? $"{status.Chat.Name} · {NumberFormat.Quantity(messages, "message")}"
            : status.Chat.Name;

        return status.State is GlobalRunChatState.Failed or GlobalRunChatState.Removed ? $"{title} · {status.Reason ?? StateLabel(status.State)}" : title;
    }

    public static string FinishedIcon(GlobalRunChatState state) => state switch
    {
        GlobalRunChatState.Failed => "✗",
        GlobalRunChatState.Empty => "∅",
        GlobalRunChatState.Removed => "−",
        _ => "✓",
    };

    public static string FinishedIconClass(GlobalRunChatState state) => state switch
    {
        GlobalRunChatState.Failed => "global-run-finished-icon global-run-finished-icon-failed",
        GlobalRunChatState.Empty or GlobalRunChatState.Removed => "global-run-finished-icon",
        _ => "global-run-finished-icon global-run-finished-icon-ok",
    };

    public static string FinishedResult(GlobalRunChatStatus status) =>
        status is { State: GlobalRunChatState.Summarized, Duration: { } duration }
            ? $"{StateLabel(status.State)} in {duration.FormatElapsed()}"
            : StateLabel(status.State);

    /// <summary>With every chosen chat up to date a run would skip them all, so the button refreshes the chat list —
    /// when the list can change at all.</summary>
    public static bool OnlyChecksForNewMessages(GlobalRunPlan plan, bool listCanChange) =>
        listCanChange && plan is { HasWork: false, SkipCount: > 0 };

    public static string StartButton(GlobalRunPlan plan, bool listCanChange) =>
        OnlyChecksForNewMessages(plan, listCanChange) ? "Check for new messages" : "Start summarizing";

    /// <param name="plan">The plan read after the check: what it found is what the run would now do.</param>
    public static string? NewMessagesCheckNote(NewMessagesCheckState state, GlobalRunPlan plan) => state switch
    {
        NewMessagesCheckState.Checking => "Refreshing the chat list…",
        NewMessagesCheckState.UpToDate => "No new messages: every selected chat is up to date.",
        NewMessagesCheckState.FoundNewMessages => FoundNewMessages(plan.DownloadCount + plan.RefreshCount),
        NewMessagesCheckState.Refused => "The chat list is still being read. Try again in a moment.",
        NewMessagesCheckState.Failed => "The chat list could not be refreshed, so nothing was checked.",
        _ => null,
    };

    private static string FoundNewMessages(int chatCount) =>
        $"{NumberFormat.Quantity(chatCount, "chat")} {(chatCount == 1 ? "has" : "have")} new messages.";

    public static string? PlanBreakdown(GlobalRunPlan plan)
    {
        if (!plan.HasWork)
            return plan.SkipCount > 0 ? "all up to date" : null;
        if (plan is { RefreshCount: 0, SkipCount: 0 })
            return "all new";
        if (plan is { DownloadCount: 0, SkipCount: 0 })
            return "refresh all";

        var parts = new List<string>();
        if (plan.DownloadCount > 0)
            parts.Add($"{NumberFormat.Integer(plan.DownloadCount)} new");
        if (plan.RefreshCount > 0)
            parts.Add($"refresh {NumberFormat.Integer(plan.RefreshCount)}");
        if (plan.SkipCount > 0)
            parts.Add($"skip {NumberFormat.Integer(plan.SkipCount)}");

        return string.Join(" · ", parts);
    }
}
