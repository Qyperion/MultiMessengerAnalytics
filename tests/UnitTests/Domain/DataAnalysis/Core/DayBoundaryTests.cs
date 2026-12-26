using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class DayBoundaryTests
{
    private static readonly DateTime Day = new(2024, 1, 15);

    [Fact]
    public void DayOf_BeforeTheStartHour_IsThePreviousDay()
    {
        // Arrange
        var boundary = new DayBoundary(4);

        // Act & Assert
        boundary.DayOf(Day.AddHours(3).AddMinutes(59)).Should().Be(Day.AddDays(-1));
        boundary.DayOf(Day.AddHours(4)).Should().Be(Day);
        boundary.DayOf(Day.AddHours(23).AddMinutes(59)).Should().Be(Day);
    }

    [Fact]
    public void DayOf_AtMidnight_IsTheCalendarDay()
    {
        // Act & Assert
        DayBoundary.Midnight.DayOf(Day).Should().Be(Day);
        DayBoundary.Midnight.DayOf(Day.AddHours(23).AddMinutes(59)).Should().Be(Day);
    }

    [Fact]
    public void DayOf_AnUnsetDate_KeepsItsOwnDay_InsteadOfThrowing()
    {
        // Act & Assert
        DayBoundary.Default.DayOf(DateTime.MinValue).Should().Be(DateTime.MinValue);
        DayBoundary.Default.DayOf(DateTime.MinValue.AddHours(1)).Should().Be(DateTime.MinValue);
        DayBoundary.Default.DayOf(DateTime.MinValue.AddDays(1).AddHours(1)).Should().Be(DateTime.MinValue);
    }

    [Theory]
    [InlineData(4, 4, 0)]
    [InlineData(4, 23, 19)]
    [InlineData(4, 3, 23)]
    [InlineData(0, 3, 3)]
    public void SinceStart_CountsFromTheStartHour_AndWrapsBeforeIt(int startHour, int hour, int expectedHours)
    {
        // Act
        var sinceStart = new DayBoundary(startHour).SinceStart(TimeSpan.FromHours(hour));

        // Assert
        sinceStart.Should().Be(TimeSpan.FromHours(expectedHours));
    }

    [Fact]
    public void ClockTimeAt_UndoesSinceStart()
    {
        // Arrange
        var boundary = new DayBoundary(4);
        var times = Enumerable.Range(0, 24).Select(hour => new TimeSpan(hour, 17, 0)).ToList();

        // Act & Assert
        times.Select(time => boundary.ClockTimeAt(boundary.SinceStart(time))).Should().Equal(times);
    }

    [Fact]
    public void MeanTimeOfDay_AveragesFromTheDayStart()
    {
        // Arrange
        var boundary = new DayBoundary(4);

        // Act & Assert
        boundary.MeanTimeOfDay([Day.AddHours(23), Day.AddHours(25)]).Should().Be(TimeSpan.Zero, "23:00 and 01:00 are both late");
        boundary.MeanTimeOfDay([Day.AddHours(3), Day.AddHours(5)]).Should().Be(TimeSpan.FromHours(16), "03:00 ends a day, 05:00 starts one");
        boundary.MeanTimeOfDay([]).Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void StartOf_IsTheStartHourOfThatDate()
    {
        // Act & Assert
        new DayBoundary(4).StartOf(Day).Should().Be(Day.AddHours(4));
        DayBoundary.Midnight.StartOf(Day.AddHours(15)).Should().Be(Day);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    public void Constructor_RejectsAnHourOutsideTheDay(int startHour)
    {
        // Act
        var create = () => new DayBoundary(startHour);

        // Assert
        create.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Default_IsTheConfiguredDefaultHour()
    {
        // Act & Assert
        DayBoundary.Default.StartHour.Should().Be(StatisticsConstants.Days.DefaultStartHour);
        new StatisticsConfiguration().DayBoundary.Should().Be(DayBoundary.Default);
    }

    [Fact]
    public void AtMidnight_EveryDayCount_IsTheCalendarDayCount()
    {
        // Arrange — a midnight boundary must reproduce plain calendar days exactly, computed here straight off the dates.
        var (messages, users) = RoundTheClockDialog();
        var configuration = new StatisticsConfiguration { DayBoundary = DayBoundary.Midnight };
        var calendarDays = messages.GroupBy(message => message.Date.Date).ToList();
        var days = calendarDays.Select(day => day.Key).ToList();

        // Act
        var analysis = new DialogAnalysisResult("midnight", "Midnight", messages, users, configuration, DialogKind.Private);

        // Assert
        var dates = analysis.UsersStatistics.Single(stats => stats.User is null).DateStatistics;
        dates.DaysWithMessages.Should().Be(days.Count);
        dates.CommunicationDuration.Should().Be((days[^1] - days[0]).Days + 1);
        dates.TopPeriodsWithMessages.Select(Span).Should().Equal(CalendarRuns(days).Select(Span));
        dates.TopPeriodsWithoutMessages.Select(Span).Should().Equal(CalendarRuns(Silences(days)).Select(Span));
        dates.CurrentStreak.Should().Be(CalendarRuns(days).Single(run => run.EndOfPeriod == days[^1]));

        foreach (var user in users)
        {
            analysis.UsersStatistics.Single(stats => stats.User?.Id == user.Id).DateStatistics.DaysWithMessages
                .Should().Be(messages.Where(message => message.FromId == user.Id).Select(message => message.Date.Date).Distinct().Count());
        }

        var biggest = calendarDays.MaxBy(day => day.Count())!;
        analysis.Highlights.BiggestDay!.Date.Should().Be(biggest.Key);
        analysis.Highlights.BiggestDay.MessagesCount.Should().Be(biggest.Count());

        var opener = analysis.DailyOpenerStatistics;
        opener.TotalDays.Should().Be(days.Count);
        opener.FirstMessageHourDistribution.Should().Equal(HourHistogram(calendarDays.Select(day => day.First())));
        opener.LastMessageHourDistribution.Should().Equal(HourHistogram(calendarDays.Select(day => day.Last())));
        foreach (var result in opener.UsersResults)
        {
            result.DaysOpened.Should().Be(calendarDays.Count(day => day.First().FromId == result.UserId));
            result.DaysClosed.Should().Be(calendarDays.Count(day => day.Last().FromId == result.UserId));
        }

        var dayPoints = analysis.BaseChartStatistics.ActivityByMessagesChart!
            .Single(series => series[ActivityChartGrouping.Day].UserId is null)[ActivityChartGrouping.Day].Points;
        dayPoints.Should().HaveCount((days[^1] - days[0]).Days + 1);
        foreach (var day in calendarDays)
            dayPoints.Single(point => point.PeriodStart == day.Key).Value.Should().Be(day.Count());
    }

    // A message every 97 minutes walks through every hour of the night; every fourth block of 60 is skipped, leaving
    // silences of several days between the streaks.
    private static (IReadOnlyList<Message> Messages, List<User> Users) RoundTheClockDialog()
    {
        var start = new DateTime(2024, 3, 1, 6, 0, 0);
        var messages = Enumerable.Range(0, 480)
            .Where(index => index / 60 % 4 != 3)
            .Select(index => new Message
            {
                MessageId = $"m{index}",
                FromId = index % 3 == 0 ? "u2" : "u1",
                Date = start.AddMinutes(index * 97L),
                Text = "text",
            })
            .ToList();

        return (messages, [new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bo" }]);
    }

    private static IEnumerable<DateTime> Silences(IReadOnlyList<DateTime> days)
    {
        var withMessages = days.ToHashSet();
        for (var day = days[0]; day <= days[^1]; day = day.AddDays(1))
        {
            if (!withMessages.Contains(day))
                yield return day;
        }
    }

    // Consecutive runs, longest first; ties keep their chronological order.
    private static List<TimePeriod> CalendarRuns(IEnumerable<DateTime> orderedDays)
    {
        var runs = new List<TimePeriod>();
        DateTime? runStart = null;
        DateTime runEnd = default;
        foreach (var day in orderedDays)
        {
            if (runStart is { } start && (day - runEnd).Days != 1)
            {
                runs.Add(new TimePeriod(start, runEnd));
                runStart = null;
            }
            runStart ??= day;
            runEnd = day;
        }
        if (runStart is { } last)
            runs.Add(new TimePeriod(last, runEnd));

        return [.. runs.OrderByDescending(run => run.PeriodDuration)];
    }

    private static (DateTime, DateTime) Span(TimePeriod period) => (period.StartOfPeriod, period.EndOfPeriod);

    private static int[] HourHistogram(IEnumerable<Message> messages)
    {
        var hours = new int[24];
        foreach (var message in messages)
            hours[message.Date.Hour]++;
        return hours;
    }
}
