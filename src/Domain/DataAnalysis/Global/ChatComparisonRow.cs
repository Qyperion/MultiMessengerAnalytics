using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

public sealed record ChatComparisonRow
{
    public required ChatSummary Summary { get; init; }

    /// <summary>Excluded from rankings while the chat's volume still counts toward merged totals and shares.</summary>
    public bool IsBelowRankingFloor { get; init; }

    /// <summary>Floored chats are included in the denominator.</summary>
    public double GlobalMessagesSharePercentage { get; init; }

    public double GlobalCharsSharePercentage { get; init; }

    public double MessagesPerActiveDay { get; init; }

    /// <summary>Statistics days from the chat's last day to the scope's last active day, never the wall clock; null for
    /// a chat without a day.</summary>
    public int? DaysQuiet { get; init; }

    public RecencyClass Recency => RecencyClassifier.Classify(DaysQuiet);
}
