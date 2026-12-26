namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

public sealed record MonthlyCallCount
{
    public int Year { get; init; }
    public int Month { get; init; }
    public int CompletedAudioCount { get; init; }
    public int CompletedVideoCount { get; init; }
    public int MissedOrDeclinedCount { get; init; }
}
