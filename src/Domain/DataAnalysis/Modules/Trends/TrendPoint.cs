namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary>Averages are null for a period with nothing to average, so they never plot as 0.</summary>
public sealed record TrendPoint
{
    public required DateTime PeriodStart { get; init; }
    public int MessagesCount { get; init; }
    public int TextMessagesCount { get; init; }
    public double? MeanMessageLength { get; init; }
    public double? MicroSharePercent { get; init; }
    public double? LongSharePercent { get; init; }

    /// <summary>The moving-average type-token ratio of the period's words, 0..1 (<see cref="Core.MovingTypeTokenRatio"/>).</summary>
    public double? VocabularyRichness { get; init; }

    /// <summary>Per text message.</summary>
    public double? MeanEmojiPerMessage { get; init; }

    public double? MeanReactionsPerMessage { get; init; }

    /// <summary>Share of messages with at least one reaction.</summary>
    public double? ReactionCoveragePercent { get; init; }

    public double? QuestionSharePercent { get; init; }
    public double? MonologueSharePercent { get; init; }
    public int ActiveDays { get; init; }
}
