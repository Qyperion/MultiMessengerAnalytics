namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;

public sealed record DailyOpenerResult
{
    public required string UserId { get; init; }
    public required string Username { get; init; }

    public int DaysOpened { get; init; }
    public int DaysClosed { get; init; }

    public double OpenerPercentage { get; init; }
    public double CloserPercentage { get; init; }

    public TimeSpan AverageFirstMessageTime { get; init; }

    public TimeSpan AverageLastMessageTime { get; init; }
}
