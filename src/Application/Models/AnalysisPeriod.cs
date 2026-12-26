using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Lives in the page address alone, never persisted; its dates are wall-clock in the display zone.</summary>
public abstract record AnalysisPeriod
{
    // The exclusive end of a period is the first day after it, which must still be a representable date.
    private const int LatestYear = 9998;

    private const int YearDigits = 4;
    private const string YearFormat = "D4";
    private const string MonthFormat = "yyyy-MM";
    private const string MonthRangeSeparator = "..";

    private protected AnalysisPeriod()
    {
    }

    public static AnalysisPeriod AllTime { get; } = new AllTimePeriod();
    public static AnalysisPeriod LastTwelveMonths { get; } = new LastMonthsPeriod(12);
    public static AnalysisPeriod LastThreeMonths { get; } = new LastMonthsPeriod(3);

    public static bool CanBeYear(int year) => year >= DateOnly.MinValue.Year && year <= LatestYear;

    public static AnalysisPeriod OfYear(int year) =>
        CanBeYear(year)
            ? new YearPeriod(year)
            : throw new ArgumentOutOfRangeException(nameof(year), year, "The year cannot bound a period.");

    public static AnalysisPeriod OfMonths(DateOnly firstMonth, DateOnly lastMonth)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstMonth.Year, LatestYear, nameof(firstMonth));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(lastMonth.Year, LatestYear, nameof(lastMonth));

        var first = firstMonth.StartOfMonth();
        var last = lastMonth.StartOfMonth();
        return first <= last ? new MonthRangePeriod(first, last) : new MonthRangePeriod(last, first);
    }

    public abstract string? QueryValue { get; }

    public abstract string Label { get; }

    /// <summary><see cref="Label"/> as it reads after "in": "No messages in the last 12 months".</summary>
    public virtual string InSentence => Label;

    /// <param name="today">The statistics day running now.</param>
    public abstract PeriodBounds? Bounds(DateOnly today);

    public static AnalysisPeriod Parse(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return AllTime;

        if (value == LastTwelveMonths.QueryValue)
            return LastTwelveMonths;

        if (value == LastThreeMonths.QueryValue)
            return LastThreeMonths;

        if (TryParseYear(value, out var year))
            return OfYear(year);

        if (TryParseMonthRange(value, out var firstMonth, out var lastMonth))
            return OfMonths(firstMonth, lastMonth);

        return AllTime;
    }

    private static bool TryParseYear(string value, out int year) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out year)
        && value.Length == YearDigits
        && CanBeYear(year);

    private static bool TryParseMonthRange(string value, out DateOnly firstMonth, out DateOnly lastMonth)
    {
        firstMonth = default;
        lastMonth = default;

        var parts = value.Split(MonthRangeSeparator);
        return parts.Length == 2
            && TryParseMonth(parts[0], out firstMonth)
            && TryParseMonth(parts[1], out lastMonth);
    }

    private static bool TryParseMonth(string value, out DateOnly month) =>
        DateOnly.TryParseExact(value, MonthFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out month)
        && month.Year <= LatestYear;

    private protected static string FormatYear(int year) => year.ToString(YearFormat, CultureInfo.InvariantCulture);

    private protected static string FormatMonth(DateOnly month) => month.ToString(MonthFormat, CultureInfo.InvariantCulture);

    private protected static string MonthRangeQueryValue(DateOnly firstMonth, DateOnly lastMonth) =>
        $"{FormatMonth(firstMonth)}{MonthRangeSeparator}{FormatMonth(lastMonth)}";

    private protected static DateTime StartOf(DateOnly day) => day.ToDateTime(TimeOnly.MinValue);
}

/// <summary><c>[From, To)</c> in whole statistics days, both at midnight: the moments run from the
/// <see cref="DayBoundary"/> hour of <see cref="From"/> to that of <see cref="To"/>.</summary>
public readonly record struct PeriodBounds(DateTime From, DateTime To)
{
    public bool Contains(DateTime moment, DayBoundary dayBoundary)
    {
        var day = dayBoundary.DayOf(moment);
        return day >= From && day < To;
    }

    /// <summary>Whether the days <c>[start, end)</c> share a day with the period.</summary>
    public bool Overlaps(DateTime start, DateTime end) => start < To && end > From;

    /// <summary>Whether every day of <c>[start, end)</c> falls in the period.</summary>
    public bool Covers(DateTime start, DateTime end) => start >= From && end <= To;
}

public sealed record AllTimePeriod : AnalysisPeriod
{
    internal AllTimePeriod()
    {
    }

    public override string? QueryValue => null;

    public override string Label => "All time";

    public override PeriodBounds? Bounds(DateOnly today) => null;
}

public sealed record LastMonthsPeriod : AnalysisPeriod
{
    internal LastMonthsPeriod(int months) => Months = months;

    public int Months { get; }

    public override string QueryValue => string.Create(CultureInfo.InvariantCulture, $"{Months}m");

    public override string Label => $"Last {Months} months";

    public override string InSentence => $"the last {Months} months";

    public override PeriodBounds? Bounds(DateOnly today) =>
        new PeriodBounds(StartOf(today.AddMonths(-Months).AddDays(1)), StartOf(today.AddDays(1)));
}

public sealed record YearPeriod : AnalysisPeriod
{
    internal YearPeriod(int year) => Year = year;

    public int Year { get; }

    public override string QueryValue => FormatYear(Year);

    public override string Label => FormatYear(Year);

    public override PeriodBounds? Bounds(DateOnly today) =>
        new PeriodBounds(new DateTime(Year, 1, 1), new DateTime(Year + 1, 1, 1));
}

public sealed record MonthRangePeriod : AnalysisPeriod
{
    internal MonthRangePeriod(DateOnly firstMonth, DateOnly lastMonth)
    {
        FirstMonth = firstMonth;
        LastMonth = lastMonth;
    }

    /// <summary>The first day of the month.</summary>
    public DateOnly FirstMonth { get; }

    /// <summary>The first day of the month.</summary>
    public DateOnly LastMonth { get; }

    public override string QueryValue => MonthRangeQueryValue(FirstMonth, LastMonth);

    public override string Label => PeriodLabel.MonthRange(StartOf(FirstMonth), StartOf(LastMonth));

    public override PeriodBounds? Bounds(DateOnly today) =>
        new PeriodBounds(StartOf(FirstMonth), StartOf(LastMonth.AddMonths(1)));
}
