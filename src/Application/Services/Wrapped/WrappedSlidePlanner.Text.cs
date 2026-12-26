using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using static MultiMessengerAnalytics.Application.Models.StatisticsDisplayConstants.Wrapped;

namespace MultiMessengerAnalytics.Application.Services.Wrapped;

public static partial class WrappedSlidePlanner
{
    private static readonly (double Fraction, string Words)[] ShareFractions =
        [(1 / 2.0, "half"), (1 / 3.0, "a third"), (1 / 4.0, "a quarter")];

    // A share this far above a round fraction, in percentage points, no longer reads as that fraction.
    private const double FractionSlackPoints = 5;

    private static string PartnerName(WrappedYearData data) => data.Partner?.Name ?? data.RecipientName;

    private static long WholePercent(double percent) => (long)Math.Round(percent, MidpointRounding.AwayFromZero);

    private static string SignedWholePercent(double percent) => NumberFormat.SignedInteger(WholePercent(percent)) + "%";

    private static WrappedText Counted(long count, string singular, string? plural = null) =>
        Strong(NumberFormat.Integer(count)) + $" {NumberFormat.Noun(count, singular, plural)}";

    private static WrappedText Join(string separator, IEnumerable<WrappedText?> parts) =>
        parts.OfType<WrappedText>().Aggregate((WrappedText?)null, (joined, part) => joined is null ? part : joined + separator + part)
        ?? "";

    // A group member folded out of the member colors takes the peak's.
    private static WrappedText Named(WrappedYearData data, string userId, string text) =>
        userId == data.Owner.UserId ? Owner(text)
        : data.Kind != DialogKind.Group ? Partner(text)
        : data.MemberColors.TryGetValue(userId, out var color) ? new WrappedText([new WrappedTextPart(text, WrappedTone.Member, color)])
        : Peak(text);

    private static WrappedText Person(WrappedYearData data, string userId, string name) =>
        Named(data, userId, userId == data.Owner.UserId ? "you" : name);

    private static WrappedText Subject(WrappedYearData data, string userId, string name) =>
        Named(data, userId, userId == data.Owner.UserId ? WrappedPerson.OwnerLabel : name);

    private static TimePeriod? Streak(WrappedCalendar calendar) =>
        calendar.LongestStreak is { PeriodDuration: >= MinStreakDays } streak ? streak : null;

    private static int? BusiestMonth(IReadOnlyList<int> months) =>
        months.Count(count => count > 0) >= MinActiveMonths ? BusiestBin.Of(months) : null;

    private static int? PeakHour(IReadOnlyList<int> hours) => hours.Any(count => count > 0) ? BusiestBin.Of(hours) : null;

    // A handful of messages says nothing of a person's hours.
    private static int? PeakHour(WrappedPerson? person) =>
        person?.Messages >= MinClockMessagesEach ? PeakHour(person.HourlyMessages) : null;

    private static string MonthName(int year, int monthIndex) => PeriodLabel.FullMonthName(new DateTime(year, monthIndex + 1, 1));

    private static string PartOfDay(int hour) => hour switch
    {
        < 4 => "night",
        < 8 => "early morning",
        < 11 => "morning",
        < 14 => "noon",
        < 18 => "afternoon",
        < 22 => "evening",
        _ => "late evening",
    };

    private static Side? Leader(double own, double other)
    {
        double total = own + other;
        if (total <= 0 || Math.Abs(own - other) / total * 100 < TakeTurnsMarginPoints)
            return null;

        return own > other ? Side.Owner : Side.Partner;
    }

    private static string? ShareInWords(double share)
    {
        foreach (var (fraction, words) in ShareFractions)
        {
            if (share >= fraction)
                return (share - fraction) * 100 > FractionSlackPoints ? $"over {words}" : words;
        }

        return null;
    }

    /// <summary>Where the times are known only to the minute, an answer within it is just that, and the seconds of a
    /// median of whole minutes are cut off.</summary>
    internal static TimeSpan AnswerTime(TimeSpan median, bool toTheSecond) =>
        toTheSecond ? median : TimeSpan.FromMinutes(Math.Floor(median.TotalMinutes));

    internal static string AnswerTimeText(TimeSpan median, bool toTheSecond) =>
        toTheSecond ? DurationFormat.FromSeconds(median.TotalSeconds) : median.FormatSpan(toTheSecond: false);

    private static string AboutHowFast(TimeSpan median, bool toTheSecond) => toTheSecond || median >= TimeSpan.FromMinutes(1)
        ? AboutHowFast(median)
        : "within a minute";

    private static string AboutHowFast(TimeSpan median) => median.TotalSeconds switch
    {
        < 10 => "within seconds",
        < 45 => $"in about {NumberFormat.Integer(Math.Round(median.TotalSeconds / 5, MidpointRounding.ToEven) * 5)} seconds",
        < 90 => "in about a minute",
        < 45 * 60 => $"in about {NumberFormat.Integer(median.TotalMinutes)} minutes",
        < 90 * 60 => "in about an hour",
        _ => $"in about {NumberFormat.Integer(median.TotalHours)} hours",
    };

    private static string SpelledOut(TimeSpan duration)
    {
        int hours = (int)duration.TotalHours;
        int minutes = duration.Minutes;
        if (hours == 0)
            return NumberFormat.Quantity(Math.Max(minutes, 1), "minute");

        return minutes == 0
            ? NumberFormat.Quantity(hours, "hour")
            : $"{NumberFormat.Quantity(hours, "hour")} {NumberFormat.Quantity(minutes, "minute")}";
    }

    private static string Compact(TimeSpan duration) => DurationFormat.FromSeconds((long)duration.TotalSeconds);

    private static string Capitalized(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    private static WrappedText Quoted(WrappedText word) => "“" + word + "”";

    private static WrappedText Owner(string text) => Part(text, WrappedTone.Owner);
    private static WrappedText Partner(string text) => Part(text, WrappedTone.Partner);
    private static WrappedText Peak(string text) => Part(text, WrappedTone.Peak);
    private static WrappedText Strong(string text) => Part(text, WrappedTone.Strong);
    private static WrappedText Part(string text, WrappedTone tone) => new([new WrappedTextPart(text, tone)]);
}
