using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using System.Numerics;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>The monthly counts of summaries on an axis without gaps: a silent period stands as zero.</summary>
public sealed class MonthlyActivityAxis
{
    public static readonly MonthlyActivityAxis Empty = new([], PeriodGrouping.Month);

    private readonly PeriodGrouping _grouping;
    private readonly Dictionary<DateTime, int> _indexByStart;

    private MonthlyActivityAxis(IReadOnlyList<DateTime> periodStarts, PeriodGrouping grouping)
    {
        PeriodStarts = periodStarts;
        _grouping = grouping;
        _indexByStart = PeriodCalendar.BuildIndex(periodStarts);
    }

    /// <param name="grouping">A month or longer: a summary keeps no shorter period.</param>
    public static MonthlyActivityAxis Between(DateTime first, DateTime last, ActivityChartGrouping grouping)
    {
        if (grouping is ActivityChartGrouping.Day or ActivityChartGrouping.Week)
            throw new ArgumentOutOfRangeException(nameof(grouping));

        var period = ActivityPeriods.ToPeriod(grouping);
        return new MonthlyActivityAxis(PeriodCalendar.EnumerateStarts(first, last, period), period);
    }

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<DateTime> PeriodStarts { get; }

    /// <summary>A total for each period; a month past either end of the axis is left out.</summary>
    public IReadOnlyList<T> Totals<T>(IEnumerable<ChatSummaryMonthlyActivity> months, Func<ChatSummaryMonthlyActivity, T> valueOf)
        where T : struct, INumber<T>
    {
        var totals = new T[PeriodStarts.Count];
        foreach (var month in months)
        {
            if (_indexByStart.TryGetValue(PeriodCalendar.Align(month.MonthStart, _grouping), out int index))
                totals[index] += valueOf(month);
        }

        return totals;
    }
}
