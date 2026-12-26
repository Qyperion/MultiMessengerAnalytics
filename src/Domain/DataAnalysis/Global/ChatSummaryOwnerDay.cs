namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>The owner's first and last message of one statistical day, in minutes from the day boundary, so a message
/// past midnight reads late, not early.</summary>
public sealed record ChatSummaryOwnerDay
{
    public DateTime Day { get; init; }
    public int FirstMinute { get; init; }
    public int LastMinute { get; init; }
}
