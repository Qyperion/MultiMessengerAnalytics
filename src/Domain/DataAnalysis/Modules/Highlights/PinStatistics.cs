using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;

/// <param name="ActorUserId">Null when the source did not tell who pinned.</param>
/// <param name="TargetMessageId">Null when the source did not tell which message was pinned.</param>
public sealed record PinEvent(DateTime Date, string? ActorUserId, string? TargetMessageId)
{
    /// <param name="history">The whole loaded history: a period's pin may well hold a message older than the period.</param>
    public Message? TargetIn(IReadOnlyCollection<Message> history) =>
        TargetMessageId is null
            ? null
            : history.FirstOrDefault(message => message.IsAuthored && message.MessageId == TargetMessageId);
}

/// <summary>Pins as the chat's service lines tell them: messages loaded before those lines were kept carry only the pinned
/// flag, which says nothing of when or by whom.</summary>
public sealed class PinStatistics
{
    public int PinsCount { get; }

    public PinEvent? Latest { get; }

    public PinStatistics(IReadOnlyCollection<Message> messages)
    {
        Message? latestLine = null;
        foreach (var message in messages)
        {
            if (message.ServiceEvent is not { Kind: ServiceEventKind.Pinned })
                continue;

            PinsCount++;
            if (latestLine is null || MessageOrder.Sent.Compare(message, latestLine) > 0)
                latestLine = message;
        }

        if (latestLine?.ServiceEvent is not { } pin)
            return;

        Latest = new PinEvent(latestLine.Date, pin.ActorUserId, pin.TargetMessageId is { Length: > 0 } targetId ? targetId : null);
    }
}
