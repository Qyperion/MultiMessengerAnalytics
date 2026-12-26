namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed record RapidFireUserResult
{
    public required string UserId { get; init; }

    public required string Username { get; init; }

    /// <summary>Of the user's text messages.</summary>
    public double RapidFireMessagesPercentage { get; init; }

    public int RapidFireBurstsCount { get; init; }

    /// <summary>Null without a burst.</summary>
    public double? AverageBurstSize { get; init; }

    /// <summary>Null without a burst.</summary>
    public int? LongestBurstSize { get; init; }
}
