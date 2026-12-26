using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;

public sealed record DayHighlight
{
    public DateTime Date { get; init; }
    public int MessagesCount { get; init; }
    public string FirstMessageId { get; init; } = string.Empty;
}

public sealed record HourHighlight
{
    public int Hour { get; init; }
    public int MessagesCount { get; init; }
}

public sealed record SessionHighlight
{
    public DateTime Start { get; init; }
    public int MessagesCount { get; init; }
    public TimeSpan Duration { get; init; }
    public string FirstMessageId { get; init; } = string.Empty;
}

public sealed record FirstMessageHighlight
{
    public string MessageId { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string UserId { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public string TextPreview { get; init; } = string.Empty;
}

public sealed record WeekdayHighlight
{
    public DayOfWeek Day { get; init; }
    public int MessagesCount { get; init; }
}

public sealed record LongestMessageHighlight
{
    public string MessageId { get; init; } = string.Empty;
    public int Chars { get; init; }
    public string UserId { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string TextPreview { get; init; } = string.Empty;
}

/// <summary>The author of the call's service message is the caller.</summary>
public sealed record CallHighlight
{
    public string MessageId { get; init; } = string.Empty;
    public int Seconds { get; init; }
    public CallType Type { get; init; }
    public string UserId { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public DateTime Date { get; init; }
}

public sealed record EmojiHighlight
{
    public string Emoji { get; init; } = string.Empty;
    public int Count { get; init; }
}

public sealed record MostReactedMessageHighlight
{
    public string MessageId { get; init; } = string.Empty;
    public int ReactionsCount { get; init; }
    public string UserId { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string TextPreview { get; init; } = string.Empty;
}

public sealed record MostActiveMemberHighlight
{
    public string UserId { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public int MessagesCount { get; init; }
}

/// <summary>Most distinct authors, not most messages.</summary>
public sealed record LiveliestDayHighlight
{
    public DateTime Date { get; init; }
    public int DistinctAuthors { get; init; }
    public int MessagesCount { get; init; }
}
