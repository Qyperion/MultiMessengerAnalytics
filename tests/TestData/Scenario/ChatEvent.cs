namespace MultiMessengerAnalytics.TestData.Scenario;

/// <summary>Something done to the chat itself or in it that is no message, no call, no pin and no change of a group's
/// members or title.</summary>
public sealed record ChatEvent(Person Author, DateTime AtUtc, ChatEventKind Kind) : Entry(Author, AtUtc)
{
    /// <summary>Of a new theme: the emoji it goes by.</summary>
    public string? Theme { get; init; }

    /// <summary>Of a new timer: how long a message stays.</summary>
    public TimeSpan? Timer { get; init; }

    /// <summary>Those asked into a call of the group.</summary>
    public IReadOnlyList<Person> Invited { get; init; } = [];
}

public enum ChatEventKind
{
    PhotoChanged,
    ThemeChanged,
    TimerChanged,
    ScreenshotTaken,
    GroupCallInvite,
}
