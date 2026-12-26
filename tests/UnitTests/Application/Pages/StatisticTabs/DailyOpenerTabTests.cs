using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class DailyOpenerTabTests
{
    [Fact]
    public void HourAxis_PastTheDayBoundary_RunsFromTheBoundaryHourRoundToTheHourBeforeIt()
    {
        // Arrange
        var tab = new DailyOpenerProbe(new DayBoundary(4));

        // Act & Assert
        tab.FirstHours.Select(bucket => bucket.HourLabel).Should().StartWith(["04", "05"]).And.EndWith(["02", "03"]);
        tab.FirstHours.Single(bucket => bucket.HourLabel == "01").Count.Should().Be(0);
        tab.LastHours.Single(bucket => bucket.HourLabel == "01").Count.Should().Be(1);
        tab.LastHours[^3].HourLabel.Should().Be("01");
    }

    [Fact]
    public void HourAxis_AtMidnight_RunsThroughTheClock()
    {
        // Arrange
        var tab = new DailyOpenerProbe(DayBoundary.Midnight);

        // Act & Assert
        tab.FirstHours.Select(bucket => bucket.HourLabel).Should().Equal(Enumerable.Range(0, 24).Select(hour => $"{hour:00}"));
    }

    [Fact]
    public void Caption_NamesTheHoursOfTheDay()
    {
        // Act
        var fourOClock = new DailyOpenerProbe(new DayBoundary(4));
        var afternoon = new DailyOpenerProbe(new DayBoundary(14));
        var midnight = new DailyOpenerProbe(DayBoundary.Midnight);

        // Assert
        (fourOClock.IsCalendar, fourOClock.Start, fourOClock.End, fourOClock.EndsWhen)
            .Should().Be((false, "04:00", "03:59", "the next morning"));
        (afternoon.Start, afternoon.End, afternoon.EndsWhen).Should().Be(("14:00", "13:59", "the next day"));
        midnight.IsCalendar.Should().BeTrue();
    }

    [Fact]
    public void DaysOpenedAndClosed_ExplainTheTermsWithTheDayStartOfTheChat()
    {
        // Arrange
        var tab = new DailyOpenerProbe(new DayBoundary(5));

        // Act
        var breakdown = tab.Breakdown;

        // Assert
        tab.Hint.Should().StartWith("Days opened — ").And.EndWith("A day starts at 05:00.");
        tab.SettingsHref.Should().Be(AppRoutes.DayStartSetting);
        breakdown.ColumnHintAt(0).Should().Be(tab.Hint);
        breakdown.ColumnHintAt(1).Should().BeNull();
        breakdown.ColumnHintAt(2).Should().Be(tab.Hint);
        breakdown.ColumnHintAt(3).Should().BeNull();
    }

    private static DialogAnalysisResult BuildNightTalk(DayBoundary dayBoundary)
    {
        var users = new[] { new User { Id = "u1", FirstName = "Ann" }, new User { Id = "u2", FirstName = "Bob" } };
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = new DateTime(2024, 5, 1, 23, 0, 0), Text = "still up?" },
            new() { MessageId = "2", FromId = "u2", Date = new DateTime(2024, 5, 2, 1, 0, 0), Text = "yes" },
        };

        return new DialogAnalysisResult(
            "p", "Private", messages, users, new StatisticsConfiguration { DayBoundary = dayBoundary }, DialogKind.Private);
    }

    private sealed class DailyOpenerProbe : DailyOpenerTabComponent
    {
        public DailyOpenerProbe(DayBoundary dayBoundary)
        {
            AppState = new ScopedAppState();
            Statistics = BuildNightTalk(dayBoundary);
        }

        public IReadOnlyList<HourBucketViewModel> FirstHours => FirstHourViewModels;
        public IReadOnlyList<HourBucketViewModel> LastHours => LastHourViewModels;
        public bool IsCalendar => IsCalendarDay;
        public string Start => DayStartText;
        public string End => DayEndText;
        public string EndsWhen => DayEndsWhen;
        public GroupBreakdown Breakdown => OpenerBreakdown;
        public string Hint => DaysOpenedClosedHint;
        public string? SettingsHref => DaysOpenedClosedSettingsHref;
    }
}
