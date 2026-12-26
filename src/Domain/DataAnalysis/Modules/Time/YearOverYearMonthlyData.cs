namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;

public sealed record YearOverYearMonthlyData
{
    public int Year { get; init; }
    public IReadOnlyList<int> MessagesByMonth { get; init; } = [];
    public int TotalForYear { get; init; }
}

public sealed record YearOverYearDelta
{
    public int FromYear { get; init; }
    public int ToYear { get; init; }
    public int Difference { get; init; }
    /// <summary>Null when the earlier year has no messages.</summary>
    public double? PercentageChange { get; init; }
}
