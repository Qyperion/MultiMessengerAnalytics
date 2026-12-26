namespace MultiMessengerAnalytics.TestData.Scenario;

/// <summary>A marked stretch of a message's text, counted in UTF-16 units.</summary>
public sealed record TextMark(MarkKind Kind, int Start, int Length)
{
    /// <summary>Where a hidden link leads.</summary>
    public string? Url { get; init; }

    /// <summary>Who a mention names.</summary>
    public Person? Person { get; init; }
}

public enum MarkKind
{
    /// <summary>An address written out in the text.</summary>
    Link,

    /// <summary>Words that lead to an address not shown.</summary>
    HiddenLink,

    /// <summary>A username after an at sign.</summary>
    Mention,

    /// <summary>Someone's name, for one without a username.</summary>
    NameMention,

    Hashtag,
    BotCommand,
    Bold,
    Italic,
    Code,
}
