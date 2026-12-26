using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class PartialPeriodsTests
{
    private static readonly DayBoundary FourOClock = new(4);

    // History from 25 May 2017; today is 20 October 2026.
    private static readonly CoveredDays LiveChat = new(new DateTime(2017, 5, 25), new DateTime(2026, 10, 20));

    [Fact]
    public void Month_RunningPastTheCoveredDays_IsInProgress()
    {
        // Act
        var current = PartialPeriods.Of(new DateTime(2026, 10, 1), TrendPeriodGrouping.Month, LiveChat);
        var previous = PartialPeriods.Of(new DateTime(2026, 9, 1), TrendPeriodGrouping.Month, LiveChat);

        // Assert
        current.Should().Be(new PartialPeriod(CoveredFrom: null, InProgress: true));
        previous.Should().BeNull();
    }

    [Fact]
    public void Month_NothingMoreComesTo_IsHeldUpToTheLastDay_AndWholeWhereThatIsItsOwn()
    {
        // Arrange
        var export = LiveChat with { LastDay = LiveChat.End };
        var endedWithAMonth = new CoveredDays(LiveChat.First, new DateTime(2026, 9, 30), LastDay: new DateTime(2026, 9, 30));

        // Act
        var cut = PartialPeriods.Of(new DateTime(2026, 10, 1), TrendPeriodGrouping.Month, export);
        var whole = PartialPeriods.Of(new DateTime(2026, 9, 1), TrendPeriodGrouping.Month, endedWithAMonth);

        // Assert
        cut.Should().Be(new PartialPeriod(CoveredFrom: null, InProgress: false, CoveredTo: new DateTime(2026, 10, 20)));
        cut!.LacksItsEnd.Should().BeTrue();
        whole.Should().BeNull();
    }

    [Fact]
    public void FirstMonth_TheHistoryBeganPartwayThrough_IsCoveredFromItsFirstDay()
    {
        // Act
        var first = PartialPeriods.Of(new DateTime(2017, 5, 1), TrendPeriodGrouping.Month, LiveChat);
        var second = PartialPeriods.Of(new DateTime(2017, 6, 1), TrendPeriodGrouping.Month, LiveChat);

        // Assert
        first.Should().Be(new PartialPeriod(new DateTime(2017, 5, 25), InProgress: false));
        second.Should().BeNull();
    }

    [Fact]
    public void FirstMonth_TheHistoryBeganOnItsFirstDay_IsWhole()
    {
        // Arrange
        var covered = new CoveredDays(new DateTime(2017, 5, 1), new DateTime(2026, 10, 20));

        // Act & Assert
        PartialPeriods.Of(new DateTime(2017, 5, 1), TrendPeriodGrouping.Month, covered).Should().BeNull();
    }

    [Fact]
    public void Year_FirstAndCurrent_AreBothPartial()
    {
        // Act
        var first = PartialPeriods.Of(new DateTime(2017, 1, 1), TrendPeriodGrouping.Year, LiveChat);
        var middle = PartialPeriods.Of(new DateTime(2025, 1, 1), TrendPeriodGrouping.Year, LiveChat);
        var current = PartialPeriods.Of(new DateTime(2026, 1, 1), TrendPeriodGrouping.Year, LiveChat);

        // Assert
        first.Should().Be(new PartialPeriod(new DateTime(2017, 5, 25), InProgress: false));
        middle.Should().BeNull();
        current.Should().Be(new PartialPeriod(CoveredFrom: null, InProgress: true));
    }

    [Fact]
    public void Year_TheHistoryBeganAndRunsIn_IsCoveredFromItsFirstDayAndInProgress()
    {
        // Arrange
        var covered = new CoveredDays(new DateTime(2026, 3, 5), new DateTime(2026, 10, 20));

        // Act & Assert
        PartialPeriods.Of(new DateTime(2026, 1, 1), TrendPeriodGrouping.Year, covered)
            .Should().Be(new PartialPeriod(new DateTime(2026, 3, 5), InProgress: true));
    }

    [Fact]
    public void Week_StartedBeforeTheFirstDay_AndTheWeekOfToday_ArePartial()
    {
        // Arrange: Wednesday 24 May 2017 to Tuesday 20 October 2026.
        var covered = new CoveredDays(new DateTime(2017, 5, 24), new DateTime(2026, 10, 20));

        // Act
        var firstWeek = PartialPeriods.Of(new DateTime(2017, 5, 22), ActivityChartGrouping.Week, covered);
        var currentWeek = PartialPeriods.Of(new DateTime(2026, 10, 19), ActivityChartGrouping.Week, covered);
        var lastWholeWeek = PartialPeriods.Of(new DateTime(2026, 10, 12), ActivityChartGrouping.Week, covered);

        // Assert
        firstWeek.Should().Be(new PartialPeriod(new DateTime(2017, 5, 24), InProgress: false));
        currentWeek.Should().Be(new PartialPeriod(CoveredFrom: null, InProgress: true));
        lastWholeWeek.Should().BeNull();
    }

    [Fact]
    public void Day_Today_IsInProgress_AndYesterdayIsWhole()
    {
        // Act & Assert
        PartialPeriods.Of(new DateTime(2026, 10, 20), ActivityChartGrouping.Day, LiveChat)!.InProgress.Should().BeTrue();
        PartialPeriods.Of(new DateTime(2026, 10, 19), ActivityChartGrouping.Day, LiveChat).Should().BeNull();
    }

    [Fact]
    public void PeriodThatEndedBeforeTheCoveredDays_IsWholeHoweverQuiet()
    {
        // Arrange: the chat fell silent in 2024; today is in 2026.
        var covered = new CoveredDays(new DateTime(2017, 5, 25), new DateTime(2026, 10, 20));

        // Act & Assert
        PartialPeriods.Of(new DateTime(2024, 1, 1), TrendPeriodGrouping.Year, covered).Should().BeNull();
        PartialPeriods.Of(new DateTime(2024, 9, 1), TrendPeriodGrouping.Month, covered).Should().BeNull();
    }

    [Fact]
    public void Slice_EndingBeforeToday_EndsWithAWholePeriod()
    {
        // Arrange: the year 2025 viewed in 2026 covers its days up to 1 January 2026.
        var covered = new CoveredDays(new DateTime(2025, 1, 1), new DateTime(2026, 1, 1));

        // Act & Assert
        PartialPeriods.Of(new DateTime(2025, 12, 1), TrendPeriodGrouping.Month, covered).Should().BeNull();
        PartialPeriods.Of(new DateTime(2025, 1, 1), TrendPeriodGrouping.Year, covered).Should().BeNull();
    }

    [Fact]
    public void BeforeTheDayBoundaryOnTheFirst_TheMonthBeforeIsStillInProgress()
    {
        // Arrange: 1 November at 02:00 is still the statistics day of 31 October, while the clock already files a message
        // sent then under November.
        var today = FourOClock.DayOf(new DateTime(2026, 11, 1, 2, 0, 0));
        var covered = new CoveredDays(new DateTime(2017, 5, 25), today);

        // Act & Assert
        today.Should().Be(new DateTime(2026, 10, 31));
        PartialPeriods.Of(new DateTime(2026, 10, 1), TrendPeriodGrouping.Month, covered)!.InProgress.Should().BeTrue();
        PartialPeriods.Of(new DateTime(2026, 11, 1), TrendPeriodGrouping.Month, covered)!.InProgress.Should().BeTrue();
    }

    [Fact]
    public void PastTheDayBoundaryOnTheFirst_TheMonthBeforeIsWhole()
    {
        // Arrange
        var today = FourOClock.DayOf(new DateTime(2026, 11, 1, 5, 0, 0));
        var covered = new CoveredDays(new DateTime(2017, 5, 25), today);

        // Act & Assert
        PartialPeriods.Of(new DateTime(2026, 10, 1), TrendPeriodGrouping.Month, covered).Should().BeNull();
        PartialPeriods.Of(new DateTime(2026, 11, 1), TrendPeriodGrouping.Month, covered)!.InProgress.Should().BeTrue();
    }

    [Fact]
    public void FirstMessageAfterMidnightOnTheFirst_BelongsToTheDayBefore_SoItsMonthIsWhole()
    {
        // Arrange
        var analysis = Analysis(new DateTime(2017, 5, 1, 2, 0, 0), new DateTime(2017, 6, 10, 12, 0, 0));
        var covered = new CoveredDays(analysis.FirstCoveredDay, new DateTime(2026, 10, 20));

        // Act & Assert
        analysis.FirstCoveredDay.Should().Be(new DateTime(2017, 4, 30));
        PartialPeriods.Of(new DateTime(2017, 5, 1), TrendPeriodGrouping.Month, covered).Should().BeNull();
    }

    [Fact]
    public void AServiceLineBeforeTheFirstMessage_OpensNoPeriod()
    {
        // Arrange — someone joined on 10 January, the first word came after midnight on the 12th.
        var messages = new[]
        {
            TestMessages.Service("1", new DateTime(2023, 1, 10, 12, 0, 0)),
            Message("2", new DateTime(2023, 1, 12, 2, 0, 0)),
            Message("3", new DateTime(2023, 6, 10, 12, 0, 0)),
        };

        // Act
        var analysis = new DialogAnalysisResult("d", "Dialog", messages, [User], Configuration, DialogKind.Group);

        // Assert
        analysis.FirstCoveredDay.Should().Be(new DateTime(2023, 1, 11));
        analysis.WholeDialogStatistics.DateStatistics.FirstMessageDay.Should().Be(analysis.FirstCoveredDay);
    }

    [Fact]
    public void FirstCoveredDay_OfASlice_IsItsFirstDayTheHistoryCovers()
    {
        // Arrange: the slice starts on 21 October 2025, its first message only on 5 November.
        var messages = new[] { Message("1", new DateTime(2025, 11, 5, 12, 0, 0)), Message("2", new DateTime(2025, 12, 1, 12, 0, 0)) };
        var window = new TimePeriod(new DateTime(2025, 10, 21), new DateTime(2026, 10, 20));

        // Act
        var slice = new DialogAnalysisResult("d", "Dialog", messages, [User], Configuration, DialogKind.Private, window: window);

        // Assert
        slice.FirstCoveredDay.Should().Be(new DateTime(2025, 10, 21));
        PartialPeriods.Of(new DateTime(2025, 11, 1), TrendPeriodGrouping.Month, new CoveredDays(slice.FirstCoveredDay, new DateTime(2026, 10, 20)))
            .Should().BeNull();
    }

    [Fact]
    public void Global_JudgesTheMonthOfTheCorpusEnd_InProgress_NotTheClock()
    {
        // Arrange: the scope's last active day is 15 March 2024, long before today.
        var result = new GlobalAnalysisResult(
        [
            Chat("a", new DateTime(2023, 2, 10), new DateTime(2024, 3, 15)),
            Chat("b", new DateTime(2023, 6, 1), new DateTime(2023, 12, 31)),
        ]);
        var covered = result.Coverage!.Value;

        // Act & Assert
        covered.Should().Be(new CoveredDays(new DateTime(2023, 2, 10), new DateTime(2024, 3, 15)));
        PartialPeriods.Of(new DateTime(2024, 3, 1), ActivityChartGrouping.Month, covered)!.InProgress.Should().BeTrue();
        PartialPeriods.Of(new DateTime(2024, 2, 1), ActivityChartGrouping.Month, covered).Should().BeNull();
        PartialPeriods.Of(new DateTime(2023, 2, 1), ActivityChartGrouping.Month, covered)!.CoveredFrom
            .Should().Be(new DateTime(2023, 2, 10));
    }

    [Fact]
    public void Global_WithoutMessages_HasNoCoverage()
    {
        // Act & Assert
        new GlobalAnalysisResult([]).Coverage.Should().BeNull();
    }

    private static readonly User User = new() { Id = "u1", FirstName = "Alice" };

    private static readonly StatisticsConfiguration Configuration = new() { DayBoundary = FourOClock };

    private static Message Message(string id, DateTime date) => new()
    {
        MessageId = id,
        FromId = User.Id,
        Date = date,
        Text = "hello",
    };

    private static DialogAnalysisResult Analysis(params DateTime[] dates) =>
        new("d", "Dialog", dates.Select((date, index) => Message(index.ToString(CultureInfo.InvariantCulture), date)).ToList(), [User], Configuration, DialogKind.Private);

    private static ChatSummary Chat(string id, DateTime firstDay, DateTime lastDay) =>
        Summaries.FromDays(id, [(firstDay, 1), (lastDay, 1)]);
}
