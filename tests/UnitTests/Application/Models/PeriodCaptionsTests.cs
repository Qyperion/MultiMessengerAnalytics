using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class PeriodCaptionsTests
{
    private static readonly DateOnly Today = new(2026, 10, 15);
    private static readonly ShownPeriod AllTime = ShownPeriod.AllTimeAsOf(Today);
    private static readonly ShownPeriod Year2025 = new(AnalysisPeriod.OfYear(2025), Today);
    private static readonly ShownPeriod LastTwelveMonths = new(AnalysisPeriod.LastTwelveMonths, Today);

    [Fact]
    public void ShownPeriod_ReachesToday_OnlyForAllTimeAndPeriodsEndingTodayOrLater()
    {
        // Act & Assert
        AllTime.ReachesToday.Should().BeTrue();
        LastTwelveMonths.ReachesToday.Should().BeTrue();
        new ShownPeriod(AnalysisPeriod.OfYear(2026), Today).ReachesToday.Should().BeTrue();
        new ShownPeriod(AnalysisPeriod.OfMonths(new DateOnly(2026, 8, 1), new DateOnly(2026, 10, 1)), Today).ReachesToday.Should().BeTrue();
        Year2025.ReachesToday.Should().BeFalse();
        new ShownPeriod(AnalysisPeriod.OfMonths(new DateOnly(2026, 1, 1), new DateOnly(2026, 9, 1)), Today).ReachesToday.Should().BeFalse();
    }

    [Fact]
    public void ShownPeriod_StreakStillRuns_UpToYesterday_OnlyInAPeriodReachingToday()
    {
        // Act & Assert
        AllTime.StillRuns(new DateTime(2026, 10, 15)).Should().BeTrue();
        AllTime.StillRuns(new DateTime(2026, 10, 14)).Should().BeTrue();
        AllTime.StillRuns(new DateTime(2026, 10, 13)).Should().BeFalse();
        AllTime.StillRuns(DateTime.MinValue).Should().BeFalse();
        new ShownPeriod(AnalysisPeriod.OfYear(2025), new DateOnly(2026, 1, 1)).StillRuns(new DateTime(2025, 12, 31)).Should().BeFalse();
    }

    [Fact]
    public void ShownPeriod_CoversItsDaysUpToToday_OrToTheEndOfAPeriodThatEndedBefore()
    {
        // Arrange
        var firstDay = new DateTime(2017, 5, 25);

        // Act & Assert
        AllTime.CoveredDays(firstDay).Should().Be(new CoveredDays(firstDay, new DateTime(2026, 10, 15)));
        LastTwelveMonths.CoveredDays(firstDay).Should().Be(new CoveredDays(firstDay, new DateTime(2026, 10, 15)));
        new ShownPeriod(AnalysisPeriod.OfYear(2026), Today).CoveredDays(firstDay).End.Should().Be(new DateTime(2026, 10, 15));
        Year2025.CoveredDays(firstDay).Should().Be(new CoveredDays(firstDay, new DateTime(2026, 1, 1), LastDay: new DateTime(2025, 12, 31)));
        (AllTime with { HistoryGoesOn = false }).CoveredDays(firstDay)
            .Should().Be(new CoveredDays(firstDay, new DateTime(2026, 10, 15), LastDay: new DateTime(2026, 10, 15)));
    }

    [Fact]
    public void ShownPeriod_NamesThePeriod_AndKeepsTheAllTimeWording()
    {
        // Act & Assert
        AllTime.InPeriodOr("all-time").Should().Be("all-time");
        Year2025.InPeriodOr("all-time").Should().Be("in 2025");
        LastTwelveMonths.InPeriodOr("all-time").Should().Be("in the last 12 months");
        new ShownPeriod(AnalysisPeriod.OfMonths(new DateOnly(2025, 8, 1), new DateOnly(2026, 10, 1)), Today)
            .InPeriod.Should().Be("in Aug 2025 – Oct 2026");
    }

    [Fact]
    public void Highlights_SayHistoryOnlyInAllTime_AndCountTheBusiestHourWithoutAPeriod()
    {
        // Arrange
        var statistics = Analyses.Private();

        // Act
        var allTime = new HighlightsProbe(statistics, AllTime);
        var year = new HighlightsProbe(statistics, Year2025);

        // Assert
        allTime.BusiestHour.Should().EndWith(" messages").And.Be(year.BusiestHour);
        allTime.FirstMessage.Should().EndWith(" of history");
        year.FirstMessage.Should().EndWith(" in 2025");
    }

    [Fact]
    public void Calls_EmptyState_NamesThePeriod()
    {
        // Act & Assert
        new CallsProbe(Analyses.Private(), AllTime).Text.Should().Be("No calls in this chat.");
        new CallsProbe(Analyses.Private(), Year2025).Text.Should().Be("No calls in 2025.");
    }

    [Fact]
    public void Roster_SilentMembers_AreThoseWhoPostedNothingInThePeriod()
    {
        // Act & Assert
        new RosterProbe(Analyses.Private(), AllTime).Silent.Should().Be("In the roster but never posted in the loaded history.");
        new RosterProbe(Analyses.Private(), Year2025).Silent.Should().Be("In the roster but posted nothing in 2025.");
    }

    [Fact]
    public void DateStatistics_CallTheStreakCurrent_OnlyWhileThePeriodRunsToToday()
    {
        // Arrange — today is the day after the chat's last active day, so its streak still runs.
        var statistics = Analyses.Private();
        var lastDay = DateOnly.FromDateTime(DayBoundary.Default.DayOf(statistics.Messages.Max(message => message.Date)));
        var today = lastDay.AddDays(1);

        // Act
        var allTime = new DatesProbe(statistics, ShownPeriod.AllTimeAsOf(today));
        var recent = new DatesProbe(statistics, new ShownPeriod(AnalysisPeriod.LastTwelveMonths, today));
        var past = new DatesProbe(statistics, new ShownPeriod(AnalysisPeriod.OfYear(lastDay.Year - 1), today));

        // Assert
        allTime.Streak.Should().Be("Current streak");
        recent.Streak.Should().Be("Current streak");
        past.Streak.Should().Be("Last streak");
        past.RowNames.Should().Contain(["Last streak", "Last streak start"]).And.NotContain("Current streak");
        allTime.RowNames.Should().Contain("Current streak");
    }

    [Fact]
    public void YearOverYear_InASingleYearPeriod_AsksForALongerOne()
    {
        // Arrange
        var statistics = Analyses.Private();
        var range = new ShownPeriod(AnalysisPeriod.OfMonths(new DateOnly(2025, 3, 1), new DateOnly(2025, 6, 1)), Today);

        // Act & Assert
        new YearOverYearProbe(statistics, AllTime).Text
            .Should().Be("Not enough history to compare years: every message falls in one year.");
        new YearOverYearProbe(statistics, Year2025).Text
            .Should().Be("Pick a longer period to compare years: 2025 is a single year.");
        new YearOverYearProbe(statistics, range).Text
            .Should().Be("Pick a longer period to compare years: Mar – Jun 2025 covers a single year.");
    }

    private sealed class HighlightsProbe : HighlightsTabComponent
    {
        public HighlightsProbe(DialogAnalysisResult statistics, ShownPeriod shown)
        {
            Statistics = statistics;
            PageShownPeriod = shown;
        }

        public new string BusiestHour => base.BusiestHour.Caption;
        public new string FirstMessage => base.FirstMessage.Caption;
    }

    private sealed class CallsProbe : CallStatisticsTabComponent
    {
        public CallsProbe(DialogAnalysisResult statistics, ShownPeriod shown)
        {
            Statistics = statistics;
            PageShownPeriod = shown;
        }

        public string Text => NoCallsText;
    }

    private sealed class RosterProbe : MembersTabComponent
    {
        public RosterProbe(DialogAnalysisResult statistics, ShownPeriod shown)
        {
            Statistics = statistics;
            PageShownPeriod = shown;
        }

        public string Silent => SilentMembersNote;
    }

    private sealed class YearOverYearProbe : YearOverYearTabComponent
    {
        public YearOverYearProbe(DialogAnalysisResult statistics, ShownPeriod shown)
        {
            Statistics = statistics;
            PageShownPeriod = shown;
        }

        public string Text => NotEnoughYearsText;
    }

    private sealed class DatesProbe : DateStatisticsTabComponent
    {
        public DatesProbe(DialogAnalysisResult statistics, ShownPeriod shown)
        {
            AppState = new ScopedAppState();
            Statistics = statistics;
            PageShownPeriod = shown;
        }

        public string Streak => StreakName;
        public IReadOnlyList<string> RowNames => TableStats.Select(stat => stat.StatName).ToList();
    }
}
