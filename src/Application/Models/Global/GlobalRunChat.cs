namespace MultiMessengerAnalytics.Application.Models.Global;

public sealed record GlobalRunChat
{
    public required GlobalChatSelection Selection { get; init; }
    public required string Name { get; init; }

    /// <summary>What the run shows of the chat, as the picker does; null where the chat lists tell no number.</summary>
    public int? PeopleMessagesCount { get; init; }

    /// <summary>At least 1, so an uncounted chat still moves the overall bar.</summary>
    public long Weight => Math.Max(1, PeopleMessagesCount ?? 0);
}
