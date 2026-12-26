namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed record ResponseLatencyUserResult
{
    public required string UserId { get; init; }

    public int TurnsCount { get; init; }

    /// <summary>Null below <see cref="StatisticsConstants.ResponseLatency.MinTurnsForMedian"/> turns.</summary>
    public TimeSpan? MedianResponse { get; init; }

    /// <inheritdoc cref="MedianResponse"/>
    public TimeSpan? MeanResponse { get; init; }

    /// <inheritdoc cref="MedianResponse"/>
    public TimeSpan? FastestResponse { get; init; }

    /// <inheritdoc cref="MedianResponse"/>
    public TimeSpan? Percentile90Response { get; init; }

    /// <summary>Percent of answered turns no longer than 5 minutes; null like <see cref="MedianResponse"/>.</summary>
    public double? WithinFiveMinutesPercent { get; init; }

    /// <inheritdoc cref="WithinFiveMinutesPercent"/>
    public double? WithinFifteenMinutesPercent { get; init; }

    /// <inheritdoc cref="WithinFiveMinutesPercent"/>
    public double? WithinThirtyMinutesPercent { get; init; }
}
