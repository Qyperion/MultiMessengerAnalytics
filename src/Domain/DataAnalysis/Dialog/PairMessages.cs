using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

/// <summary>Two members' messages out of a group, for the analysis that shows them as a chat of their own. A reply stays one
/// only when it answers the other member, by the rule every reply count of the group shares: a reply to anyone else, to
/// oneself or to a message the history lacks reads there as a plain message, so its counts, times and chains stand on the
/// replies the two sent each other.</summary>
public static class PairMessages
{
    /// <returns>The group's own message objects, except a copy without its reply link in place of each reply that does
    /// not answer the other member: the group's analysis keeps reading the originals.</returns>
    public static IReadOnlyList<Message> Of(IReadOnlyCollection<Message> groupMessages, string userIdA, string userIdB)
    {
        ArgumentNullException.ThrowIfNull(groupMessages);

        var pairIds = new HashSet<string>(StringComparer.Ordinal) { userIdA, userIdB };
        var replies = new ReplyGraph(groupMessages as IReadOnlyList<Message> ?? [.. groupMessages]);

        var messages = new List<Message>();
        foreach (var message in groupMessages)
        {
            if (!pairIds.Contains(message.FromId))
                continue;

            messages.Add(string.IsNullOrEmpty(message.ReplyToMessageId) || replies.TryGetRepliedMessage(message, pairIds, out _)
                ? message
                : message.WithoutReply());
        }

        return messages;
    }
}
