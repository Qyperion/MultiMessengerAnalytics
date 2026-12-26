namespace MultiMessengerAnalytics.Application.Charting;

public sealed record PeriodPeak(int Index, string Period, decimal Value)
{
    /// <summary>The earliest of the busiest periods the chart draws, a partial one too: its column is drawn as tall as
    /// the others, and the peak liveliness above counts it as well. Null unless at least two periods are compared and
    /// the busiest has anything in it.</summary>
    public static PeriodPeak? Of(IReadOnlyList<string> periods, IReadOnlyList<decimal> values)
    {
        PeriodPeak? peak = null;
        int compared = Math.Min(periods.Count, values.Count);
        for (int index = 0; index < compared; index++)
        {
            if (peak is null || values[index] > peak.Value)
                peak = new PeriodPeak(index, periods[index], values[index]);
        }

        return compared >= MinComparedPeriods && peak is { Value: > 0 } ? peak : null;
    }

    private const int MinComparedPeriods = 2;
}
