namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>A year without messages between the first and the last is a row of zeros, as in <c>YearOverYearStatistics</c>.</summary>
public sealed record GlobalYearActivity
{
    public int Year { get; init; }
    public int MessagesCount { get; init; }
    public long CharsCount { get; init; }
    public int? MessagesDelta { get; init; }

    /// <summary><see langword="null"/> for the first year and after a year without messages.</summary>
    public double? MessagesDeltaPercentage { get; init; }
}
