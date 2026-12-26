namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

internal static class DayRuns
{
    /// <param name="ascendingDistinctDays">Days already on the <see cref="DayBoundary"/>.</param>
    public static List<TimePeriod> Of(IReadOnlyList<DateTime> ascendingDistinctDays)
    {
        var runs = new List<TimePeriod>();
        if (ascendingDistinctDays.Count == 0)
            return runs;

        var start = ascendingDistinctDays[0];
        for (int i = 1; i < ascendingDistinctDays.Count; i++)
        {
            if ((ascendingDistinctDays[i] - ascendingDistinctDays[i - 1]).Days == 1)
                continue;

            runs.Add(new TimePeriod(start, ascendingDistinctDays[i - 1]));
            start = ascendingDistinctDays[i];
        }

        runs.Add(new TimePeriod(start, ascendingDistinctDays[^1]));
        return runs;
    }
}
