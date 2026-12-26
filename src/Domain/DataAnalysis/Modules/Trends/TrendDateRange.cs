using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

// Session, reply and initiative series bucket over their own item dates, which can be narrower than the dialog's.
internal readonly record struct TrendDateRange(DateTime First, DateTime Last)
{
    public bool HasPeriodOf(DateTime date, PeriodGrouping grouping)
    {
        var start = PeriodCalendar.Align(date, grouping);
        return start >= PeriodCalendar.Align(First, grouping) && start <= PeriodCalendar.Align(Last, grouping);
    }
}
