namespace MultiMessengerAnalytics.Application.Models.Global;

public enum GlobalChatResult
{
    Summarized,

    /// <summary>The stored summary is current, or a recompute-only run found nothing to recompute.</summary>
    Skipped,

    Empty,

    /// <summary>Out of the conversation lists with no messages kept to summarize again: its stored summary is dropped.</summary>
    Removed,

    Failed,
}
