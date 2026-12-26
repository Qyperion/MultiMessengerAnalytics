namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;

public sealed record FastestReplierRecord
{
    public required string UserId { get; init; }
    public required string Username { get; init; }

    public double MedianResponseTimeMinutes { get; init; }

    public int ReplyCount { get; init; }
}

public sealed record MostRepliedMessageRecord
{
    public required string MessageId { get; init; }
    public required string UserId { get; init; }
    public required string Username { get; init; }

    /// <summary>From authors other than the message's own author.</summary>
    public int ReplyCount { get; init; }

    public DateTime Date { get; init; }
    public required string TextPreview { get; init; }
}

public sealed record LongestThreadRecord
{
    /// <summary>Root plus every descendant reply.</summary>
    public int Length { get; init; }

    public int DistinctParticipants { get; init; }
    public required string StarterMessageId { get; init; }
    public required string StarterUserId { get; init; }
    public required string StarterUsername { get; init; }
    public required string StarterPreview { get; init; }
    public DateTime StartDate { get; init; }
}

public sealed record MostMentionedRecord
{
    public required string UserId { get; init; }
    public required string Username { get; init; }
    public int MentionsReceived { get; init; }
}

public sealed record BiggestSessionRecord
{
    public DateTime Start { get; init; }
    public int DistinctSpeakers { get; init; }
    public int MessagesCount { get; init; }
}

public sealed record TimeOfDayRecord
{
    public required string UserId { get; init; }
    public required string Username { get; init; }

    /// <summary>A clock time, not a duration.</summary>
    public TimeSpan MeanTimeOfDay { get; init; }
}
