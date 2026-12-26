namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

public static class ChatSummaryStaleness
{
    /// <summary>Pass null scouted values when unknown: new messages then go undetected until the next load.</summary>
    /// <param name="scoutedLastMessageDate">Wall clock in the user's zone, not the UTC instant the conversation list
    /// holds.</param>
    /// <param name="scoutedContentStamp">Null where the provider names no content: older messages then count as
    /// unchanged, as a live account's do.</param>
    public static SummaryStaleness Classify(
        ChatSummary summary,
        SummaryBasis currentBasis,
        string? scoutedLastMessageId,
        DateTime? scoutedLastMessageDate,
        string? scoutedContentStamp)
    {
        ArgumentNullException.ThrowIfNull(summary);

        if (HasChangedSince(
                summary.LastMessageId, summary.CoveredLastMessageDate, summary.ContentStamp,
                scoutedLastMessageId, ComparableDate(scoutedLastMessageDate, summary.ZonesKey, currentBasis.ZonesKey), scoutedContentStamp))
        {
            return SummaryStaleness.NeedsDownload;
        }

        if (summary.SchemaVersion != ChatSummary.CurrentSchemaVersion || !summary.IsBuiltUnder(currentBasis))
            return SummaryStaleness.NeedsRecompute;

        return SummaryStaleness.Fresh;
    }

    /// <summary>Each date is the wall clock of its own zones, so under other zones than the ones a run read in the same
    /// message would read as a later one: the scouted date then tells nothing.</summary>
    public static DateTime? ComparableDate(DateTime? scoutedLastMessageDate, string? readZonesKey, string currentZonesKey) =>
        string.Equals(readZonesKey, currentZonesKey, StringComparison.Ordinal) ? scoutedLastMessageDate : null;

    /// <summary>New messages or other content since what a run read; a null scouted value tells nothing.</summary>
    public static bool HasChangedSince(
        string? readLastMessageId,
        DateTime? readLastMessageDate,
        string? readContentStamp,
        string? scoutedLastMessageId,
        DateTime? scoutedLastMessageDate,
        string? scoutedContentStamp)
    {
        bool hasNewMessages =
            (!string.IsNullOrEmpty(scoutedLastMessageId)
                && !string.Equals(scoutedLastMessageId, readLastMessageId, StringComparison.Ordinal))
            || (scoutedLastMessageDate is { } scoutedDate && (readLastMessageDate is not { } readDate || scoutedDate > readDate));
        bool hasOtherContent = scoutedContentStamp is not null
            && !string.Equals(scoutedContentStamp, readContentStamp, StringComparison.Ordinal);
        return hasNewMessages || hasOtherContent;
    }
}
