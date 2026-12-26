using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>The single implementation of the "initiative" rule: the first message with an author, and every one that
/// follows a silence of at least the gap since the previous one with an author. A line with no author neither breaks
/// a silence nor starts a conversation.</summary>
internal static class InitiativeDetector
{
    public static IReadOnlyList<InitiativeEvent> Detect(IReadOnlyList<Message> orderedMessages, TimeSpan gapThreshold)
    {
        var events = new List<InitiativeEvent>();
        DateTime? previousAuthored = null;

        foreach (var message in orderedMessages)
        {
            if (!message.IsAuthored)
                continue;

            if (previousAuthored is not { } previous || message.Date - previous >= gapThreshold)
                events.Add(new InitiativeEvent(message.Date, message.FromId));
            previousAuthored = message.Date;
        }

        return events;
    }
}
