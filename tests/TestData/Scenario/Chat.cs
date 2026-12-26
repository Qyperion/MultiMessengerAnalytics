namespace MultiMessengerAnalytics.TestData.Scenario;

/// <param name="Id">Of a chat with one person, that person's id; of the chat with oneself, the owner's.</param>
/// <param name="Members">The owner among them.</param>
/// <param name="History">Oldest first.</param>
public sealed record Chat(long Id, ChatKind Kind, string Name, IReadOnlyList<Person> Members, IReadOnlyList<Entry> History)
{
    /// <summary>A group's member list with ranks; empty for any other chat.</summary>
    public IReadOnlyList<RosterPlace> Roster { get; init; } = [];

    /// <summary>The owner is no longer in it.</summary>
    public bool OwnerHasLeft { get; init; }

    /// <summary>A channel shows who wrote each post.</summary>
    public bool SignsPosts { get; init; }

    public IEnumerable<Message> Messages => History.OfType<Message>();

    /// <summary>The partner of a chat with one person or a bot, the owner of the chat with oneself.</summary>
    public Person Partner(Person owner) => Kind switch
    {
        ChatKind.Self => owner,
        ChatKind.Private or ChatKind.Bot => Members.Single(member => member.Id != owner.Id),
        _ => throw new InvalidOperationException($"A {Kind} chat has no single partner."),
    };
}
