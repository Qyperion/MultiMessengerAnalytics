namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary>Empty periods are kept with zero counts so a gap in attention reads as a gap.</summary>
public sealed record InfluenceTrendPoint
{
    public required DateTime PeriodStart { get; init; }

    /// <summary>Dated at the reply.</summary>
    public int RepliesReceived { get; init; }

    /// <summary>Dated at the message, since a reaction carries no timestamp.</summary>
    public int ReactionsReceived { get; init; }

    public int ReceivedEngagement => RepliesReceived + ReactionsReceived;
}
