using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>A chat a run read and found without a message of a person, with the last message and content it read: the
/// chat stays empty until the conversation list shows something newer. Kept apart from the summaries, which the merge
/// reads every one of.</summary>
/// <param name="LastMessageDate">Wall clock in the zones of <paramref name="ZonesKey"/>.</param>
/// <param name="ZonesKey"><see cref="SummaryBasis.ZonesKey"/> of the run that dated the message.</param>
public sealed record EmptyChatMark(
    DialogKind DialogKind, string DialogId, string? LastMessageId, DateTime? LastMessageDate, string? ContentStamp, string? ZonesKey)
{
    /// <param name="scoutedLastMessageDate">Wall clock in the zones of <paramref name="currentZonesKey"/>.</param>
    public bool HoldsFor(
        string currentZonesKey, string? scoutedLastMessageId, DateTime? scoutedLastMessageDate, string? scoutedContentStamp) =>
        !ChatSummaryStaleness.HasChangedSince(
            LastMessageId, LastMessageDate, ContentStamp,
            scoutedLastMessageId, ChatSummaryStaleness.ComparableDate(scoutedLastMessageDate, ZonesKey, currentZonesKey), scoutedContentStamp);
}
