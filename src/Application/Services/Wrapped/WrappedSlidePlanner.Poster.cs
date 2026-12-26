using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Models.StatisticsDisplayConstants.Wrapped;

namespace MultiMessengerAnalytics.Application.Services.Wrapped;

public static partial class WrappedSlidePlanner
{
    // Two rows of three on the poster.
    private const int MaxPosterFacts = 6;

    private static WrappedSlideData Poster(WrappedYearData data)
    {
        string eyebrow = data.Kind == DialogKind.Group ? data.RecipientName : $"You & {PartnerName(data)}";
        var facts = data.Kind == DialogKind.Group ? GroupPosterFacts(data) : PosterFacts(data);
        return Slide(WrappedSlideKind.Poster, data, eyebrow, data.Year.ToString(CultureInfo.InvariantCulture)) with
        {
            Tiles = facts.OfType<WrappedTile>().Take(MaxPosterFacts).ToList(),
        };
    }

    // In the poster's fill order; a fact below its floor leaves its place to the next.
    private static IEnumerable<WrappedTile?> PosterFacts(WrappedYearData data)
    {
        yield return new WrappedTile(
            "Messages",
            NumberFormat.Integer(data.TotalMessages),
            PlainlyComparableYear(data) is { } previous
                ? $"{SignedWholePercent(previous.ChangePercentage)} vs {previous.Year}"
                : "between the two of you");

        var calendar = data.PersonalCalendar;
        yield return new WrappedTile(
            "Days in touch",
            NumberFormat.Integer(calendar.DaysWithMessages),
            Streak(calendar) is { } streak ? $"streak · {NumberFormat.Quantity(streak.PeriodDuration, "day")}" : "with messages");

        yield return BusiestMonthFact(data, "Busiest month");
        yield return BiggestDayFact(calendar);

        if (data.Owner.TopWords is [{ Count: >= StatisticsDisplayConstants.Highlights.MinUsesForTopWord } word, ..])
            yield return new WrappedTile("Your word", word.Word, NumberFormat.Quantity(word.Count, "time"), WrappedTone.Owner);

        if (data.TotalMessages >= MinClockMessages && PeakHour(data.HourlyMessages) is { } hour)
        {
            string caption = (PeakHour(data.Partner), PeakHour(data.Owner)) switch
            {
                ({ } theirs, { } mine) when PartOfDay(theirs) == PartOfDay(mine) => $"{PartOfDay(mine)} for both of you",
                ({ } theirs, { } mine) => $"{PartnerName(data)} {PartOfDay(theirs)} · you {PartOfDay(mine)}",
                _ => PartOfDay(hour),
            };
            yield return new WrappedTile("Busiest hour", ClockFormat.Hour(hour), caption);
        }

        if (data.SessionsCount > 0)
            yield return new WrappedTile("Conversations", NumberFormat.Integer(data.SessionsCount), "each after a pause");
    }

    private static IEnumerable<WrappedTile?> GroupPosterFacts(WrappedYearData data)
    {
        yield return new WrappedTile("Messages", NumberFormat.Integer(data.TotalMessages), "from the whole group");
        yield return new WrappedTile("Members who spoke", NumberFormat.Integer(data.People.Count(person => person.Messages > 0)), $"in {data.Year}");
        yield return BusiestMonthFact(data, "Busiest month");
        yield return BiggestDayFact(data.Calendar);

        if (data.WordOfTheYear is { } word && data.TotalMessages >= MinWordYearMessages)
            yield return new WrappedTile("The group’s word", word.Word, "the most used", WrappedTone.Peak);

        if (data.Owner.Messages > 0)
            yield return new WrappedTile("Your messages", NumberFormat.Integer(data.Owner.Messages), data.InGroup is { } inGroup
                ? $"{NumberFormat.Ordinal(inGroup.OwnerRank)} of {NumberFormat.Integer(inGroup.AuthorsCount)}"
                : "in the group", WrappedTone.Owner);
    }

    private static WrappedTile? BusiestMonthFact(WrappedYearData data, string label) =>
        BusiestMonth(data.MonthlyMessages) is { } month
            ? new WrappedTile(label, MonthColumnLabel(month), NumberFormat.Quantity(data.MonthlyMessages[month], "message"), WrappedTone.Peak)
            : null;

    private static WrappedTile? BiggestDayFact(WrappedCalendar calendar) =>
        calendar.BiggestDay is { } day
            ? new WrappedTile("Biggest day", ShortDay(day.Day), NumberFormat.Quantity(day.Messages, "message"))
            : null;

    private static string MonthColumnLabel(int monthIndex) => CalendarNames.ShortMonths[monthIndex];

    // The card is too narrow for the month's whole name.
    private static string ShortDay(DateTime day) =>
        $"{day.Day.ToString(CultureInfo.InvariantCulture)} {MonthColumnLabel(day.Month - 1)}";
}
