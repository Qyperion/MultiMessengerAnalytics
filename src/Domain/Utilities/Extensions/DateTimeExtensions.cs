namespace MultiMessengerAnalytics.Domain.Utilities.Extensions;

public static class DateTimeExtensions
{
    extension(DateTime dt)
    {
        public DateTime StartOfWeek(DayOfWeek startOfWeek)
        {
            int diff = (7 + (dt.DayOfWeek - startOfWeek)) % 7;
            return dt.AddDays(-1 * diff).Date;
        }

        public DateTime StartOfMonth() => new(dt.Year, dt.Month, 1);

        public DateTime StartOfQuarter()
        {
            int quarterNumber = ToQuarterNumber(dt);
            return new DateTime(dt.Year, (quarterNumber - 1) * 3 + 1, 1);
        }

        public DateTime StartOfYear() => new(dt.Year, 1, 1);

        public int ToQuarterNumber() => (dt.Month - 1) / 3 + 1;

        public int MonthIndex() => dt.Year * 12 + (dt.Month - 1);

        /// <summary>Calendar months; the days are ignored.</summary>
        public int MonthsUntil(DateTime to) => to.MonthIndex() - dt.MonthIndex();
    }

    extension(DateOnly day)
    {
        public DateOnly StartOfMonth() => new(day.Year, day.Month, 1);
    }
}
