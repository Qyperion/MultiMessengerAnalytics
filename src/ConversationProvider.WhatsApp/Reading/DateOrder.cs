namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

internal enum DateOrder
{
    DayMonthYear,
    MonthDayYear,
    YearMonthDay,
}

/// <param name="IsGuessed">Nothing in the file told the day from the month: the order is the one its separator
/// usually has.</param>
internal readonly record struct ResolvedOrder(DateOrder Order, bool IsGuessed);

/// <summary>Which of the first two numbers of a file's dates is the day: the one above twelve, as most of the dates
/// that have such a number tell; else the order under which the dates do not go back; else what the separator usually
/// means. WhatsApp Web writes its own order whatever the region.</summary>
internal static class DateOrders
{
    // A two-digit year is of this century.
    private const int TwoDigitYearBase = 2000;

    private const int FirstGregorianYear = 2000;
    private const int LastGregorianYear = 2099;

    private const int LastMonth = 12;

    public static ResolvedOrder Resolve(IReadOnlyList<LineDate> dates, DateShape shape, bool isWeb)
    {
        if (isWeb)
            return new ResolvedOrder(DateOrder.MonthDayYear, IsGuessed: false);

        if (shape.IsYearFirst)
            return new ResolvedOrder(DateOrder.YearMonthDay, IsGuessed: false);

        if (OrderTheDatesTell(dates) is { } told)
            return new ResolvedOrder(told, IsGuessed: false);

        var isDayFirstSteady = IsSteady(dates, DateOrder.DayMonthYear);
        if (isDayFirstSteady != IsSteady(dates, DateOrder.MonthDayYear))
            return new ResolvedOrder(isDayFirstSteady ? DateOrder.DayMonthYear : DateOrder.MonthDayYear, IsGuessed: false);

        var bySeparator = shape is { DateSeparator: '/', HasHalfDay: true } ? DateOrder.MonthDayYear : DateOrder.DayMonthYear;
        return new ResolvedOrder(bySeparator, IsGuessed: dates.Any(date => date.First != date.Second));
    }

    // A line pasted from another export may tell the other order, but it comes inside a message, after WhatsApp's own
    // lines: at a tie the first date that tells wins.
    private static DateOrder? OrderTheDatesTell(IReadOnlyList<LineDate> dates)
    {
        DateOrder? first = null;
        var dayFirstLead = 0;
        foreach (var date in dates)
        {
            var isDayFirst = date.First > LastMonth;
            if (isDayFirst == date.Second > LastMonth)
                continue;

            first ??= isDayFirst ? DateOrder.DayMonthYear : DateOrder.MonthDayYear;
            dayFirstLead += isDayFirst ? 1 : -1;
        }

        return dayFirstLead switch
        {
            > 0 => DateOrder.DayMonthYear,
            < 0 => DateOrder.MonthDayYear,
            _ => first,
        };
    }

    /// <summary>The year is of another calendar: the Buddhist, the Persian, the Hebrew one.</summary>
    public static bool IsOfOtherCalendar(LineDate date, DateOrder order) =>
        YearOf(date, order) is >= 100 and (< FirstGregorianYear or > LastGregorianYear);

    /// <returns>Null when the date or the time does not exist, or the year is of another calendar.</returns>
    public static DateTime? LocalTimeOf(LineDate date, DateOrder order)
    {
        if (IsOfOtherCalendar(date, order))
            return null;

        var (month, day) = order switch
        {
            DateOrder.DayMonthYear => (date.Second, date.First),
            DateOrder.MonthDayYear => (date.First, date.Second),
            _ => (date.Second, date.Third),
        };
        var year = YearOf(date, order);
        if (year < 100)
            year += TwoDigitYearBase;

        if (HourOf(date) is not { } hour || month is < 1 or > LastMonth || day < 1 || day > DateTime.DaysInMonth(year, month)
            || date.Minute > 59 || date.Seconds > 59)
        {
            return null;
        }

        return new DateTime(year, month, day, hour, date.Minute, date.Seconds, DateTimeKind.Unspecified);
    }

    private static int YearOf(LineDate date, DateOrder order) => order == DateOrder.YearMonthDay ? date.First : date.Third;

    // A twelve-hour clock writes 12 or 0 for the first hour of its half, as the region has it.
    private static int? HourOf(LineDate date) => date.HalfDay switch
    {
        HalfDay.Morning when date.Hour <= 12 => date.Hour % 12,
        HalfDay.Afternoon when date.Hour <= 12 => date.Hour % 12 + 12,
        HalfDay.None or HalfDay.Unknown when date.Hour <= 23 => date.Hour,
        _ => null,
    };

    private static bool IsSteady(IReadOnlyList<LineDate> dates, DateOrder order)
    {
        for (var at = 1; at < dates.Count; at++)
        {
            if (DayKey(dates[at], order) < DayKey(dates[at - 1], order))
                return false;
        }

        return true;
    }

    private static int DayKey(LineDate date, DateOrder order) => order == DateOrder.DayMonthYear
        ? (date.Third * 100 + date.Second) * 100 + date.First
        : (date.Third * 100 + date.First) * 100 + date.Second;
}
