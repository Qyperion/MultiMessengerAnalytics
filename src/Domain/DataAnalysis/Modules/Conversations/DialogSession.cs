using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed record DialogSession
{
    public int Index { get; init; }
    public DateTime Start { get; init; }
    public DateTime End { get; init; }
    public TimeSpan Duration => End - Start;

    /// <summary>Never empty, and messages with an author only: <see cref="DialogSessionStatistics"/> leaves every line with
    /// none (someone joined, the group renamed, a pin) out of a session.</summary>
    public required IReadOnlyList<Message> Messages { get; init; }

    public string StarterUserId => Messages[0].FromId;
    public string CloserUserId => Messages[^1].FromId;

    public TimeSpan? GapBefore { get; init; }

    /// <summary>The rule of the conversational response time: an answer is a change of author within a session. A
    /// message dated before the one it follows is clock skew, no answer.</summary>
    public IEnumerable<(Message Previous, Message Answer)> Answers()
    {
        for (int index = 1; index < Messages.Count; index++)
        {
            var previous = Messages[index - 1];
            var answer = Messages[index];
            if (!string.Equals(previous.FromId, answer.FromId, StringComparison.Ordinal) && answer.Date >= previous.Date)
                yield return (previous, answer);
        }
    }
}
