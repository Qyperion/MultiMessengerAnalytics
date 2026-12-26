namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed record HourlyActivityOverlap
{
    public int Hour { get; init; }
    public double OverlapScore { get; init; }
}
