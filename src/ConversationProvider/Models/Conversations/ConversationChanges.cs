namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

/// <summary>What newly read data does, or did, to the conversations a provider keeps.</summary>
public sealed record ConversationChanges
{
    /// <summary>Kept, but with other content than before.</summary>
    public IReadOnlyList<ChangedConversation> Updated { get; init; } = [];

    public IReadOnlyList<ChangedConversation> Added { get; init; } = [];

    public IReadOnlyList<ChangedConversation> Removed { get; init; } = [];

    public int Unchanged { get; init; }

    /// <summary>UTC; the latest message of everything kept afterwards, null when nothing holds a message.</summary>
    public DateTime? DataEndsAtUtc { get; init; }
}

public sealed record ChangedConversation(ConversationKind Kind, string Id, string Name);
