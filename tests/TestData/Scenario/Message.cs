namespace MultiMessengerAnalytics.TestData.Scenario;

/// <param name="Text">Empty for an attachment sent without a caption.</param>
public sealed record Message(Person Author, DateTime AtUtc, string Text) : Entry(Author, AtUtc)
{
    /// <summary>An earlier message of the same chat.</summary>
    public Message? Answers { get; init; }

    public DateTime? EditedAtUtc { get; init; }

    public Forward? Forwarded { get; init; }

    public IReadOnlyList<TextMark> Marks { get; init; } = [];

    public Attachment? Attachment { get; init; }

    public IReadOnlyList<Reaction> Reactions { get; init; } = [];

    /// <summary>The inline bot the message was written through.</summary>
    public Person? ViaBot { get; init; }

    /// <summary>Shared by the photos and videos sent together as one album.</summary>
    public string? Album { get; init; }

    /// <summary>Set on a channel's post.</summary>
    public PostCounters? Counters { get; init; }
}
