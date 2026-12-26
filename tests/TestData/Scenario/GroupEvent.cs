namespace MultiMessengerAnalytics.TestData.Scenario;

/// <param name="Author">Who made the change: the one who joined or left by themself, or the one who added or removed others.</param>
public sealed record GroupEvent(Person Author, DateTime AtUtc, GroupChange Change) : Entry(Author, AtUtc)
{
    /// <summary>Those added or removed, or the first members of a group just created.</summary>
    public IReadOnlyList<Person> Members { get; init; } = [];

    /// <summary>The group's new name, for a rename and for the group's creation.</summary>
    public string? Title { get; init; }
}

public enum GroupChange
{
    Created,
    Added,
    JoinedByLink,
    Left,
    Removed,
    Renamed,
}

/// <summary>Someone pinned an earlier message of the chat.</summary>
public sealed record Pin(Person Author, DateTime AtUtc, Message Pinned) : Entry(Author, AtUtc);
