using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>The one rule a message record is picked by: the greatest positive value, a tie going to the earlier message,
/// then to the ordinally first id — so the pick never depends on the order the messages come in.</summary>
internal static class TopMessage
{
    public static (Message Message, int Value)? Of(IEnumerable<Message> messages, Func<Message, int> value) =>
        Of(messages.Select(message => (message, value(message))));

    /// <summary>The longest text message, by its characters.</summary>
    public static (Message Message, int Value)? LongestText(IEnumerable<Message> messages) =>
        Of(messages.WithText(), message => message.Text?.Length ?? 0);

    public static (Message Message, int Value)? Of(IEnumerable<(Message Message, int Value)> candidates)
    {
        (Message Message, int Value)? top = null;
        foreach (var candidate in candidates)
        {
            if (candidate.Value > 0 && (top is not { } current || Outranks(candidate, current)))
                top = candidate;
        }
        return top;
    }

    /// <summary>The <paramref name="count"/> greatest positive values by the same rule, best first.</summary>
    public static IReadOnlyList<(Message Message, int Value)> Top(IEnumerable<(Message Message, int Value)> candidates, int count) =>
        candidates.Where(candidate => candidate.Value > 0).Order(Ranking).Take(count).ToList();

    private static readonly Comparer<(Message Message, int Value)> Ranking = Comparer<(Message Message, int Value)>.Create(
        (first, second) => Outranks(first, second) ? -1 : Outranks(second, first) ? 1 : 0);

    private static bool Outranks((Message Message, int Value) candidate, (Message Message, int Value) current)
    {
        if (candidate.Value != current.Value)
            return candidate.Value > current.Value;
        if (candidate.Message.Date != current.Message.Date)
            return candidate.Message.Date < current.Message.Date;
        return string.CompareOrdinal(candidate.Message.MessageId, current.Message.MessageId) < 0;
    }
}
