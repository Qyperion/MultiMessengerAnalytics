namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

public record TimePeriod
{
    public TimePeriod(DateTime startOfPeriod, DateTime endOfPeriod)
    {
        if (endOfPeriod < startOfPeriod)
            throw new ArgumentException("End period can't be earlier than start", nameof(endOfPeriod));

        StartOfPeriod = startOfPeriod;
        EndOfPeriod = endOfPeriod;
        PeriodDuration = (EndOfPeriod - StartOfPeriod).Days + 1;
    }

    public DateTime StartOfPeriod { get; }
    public DateTime EndOfPeriod { get; }
    public int PeriodDuration { get; }
}
