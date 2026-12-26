using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>How the Influence tabs name a member's received engagement where the source tells replies, reactions or
/// both; a source that tells neither gets no Influence tabs.</summary>
public readonly record struct ReceivedEngagementWords(bool Replies, bool Reactions, ShownPeriod Period)
{
    private bool Both => Replies && Reactions;

    /// <summary>"reactions and replies", "replies" or "reactions".</summary>
    public string Listed => Both ? "reactions and replies" : Replies ? "replies" : "reactions";

    private string AnyOne => Both ? "a reply or a reaction" : Replies ? "a reply" : "a reaction";

    public string NoMemberReceivedText =>
        Period.IsAllTime ? $"No member has received {AnyOne} yet." : $"No member received {AnyOne} {Period.InPeriod}.";

    public string NoneOverTimeText =>
        $"No {(Both ? "replies or reactions" : Listed)} {Period.InPeriodOr("yet")} — there is no received engagement to chart over time.";

    public string PerHundredMessagesHint(int fromMessages) =>
        $"{char.ToUpperInvariant(Listed[0])}{Listed[1..]} received per 100 messages sent, from {fromMessages} messages sent.";

    public string RankedByCaption => Both ? "Ranked by received engagement (reactions + replies)." : $"Ranked by {Listed} received.";

    /// <param name="leavesMembersOut">Whether anyone who received engagement is past the drawn top.</param>
    public string DrawnMembersCaption(bool leavesMembersOut) =>
        (leavesMembersOut ? $"Top members by {Received}; the quieter tail is not shown." : $"Members by {Received}; everyone who received any is shown.")
        + (Reactions
            ? $" Reactions are dated at the message they sit on{(Replies ? ", replies at the reply" : "")} — a reaction carries no timestamp of its own."
            : "");

    private string Received => Both ? "total received engagement (replies + reactions)" : $"{Listed} received";
}
