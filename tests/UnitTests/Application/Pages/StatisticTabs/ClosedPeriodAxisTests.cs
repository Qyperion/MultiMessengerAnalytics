using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

/// <summary>A closed period ends at the day start after its last day, so New Year's night belongs to the old year's slice
/// while its messages stand in the new year on the clock: no axis draws that month or that year.</summary>
public class ClosedPeriodAxisTests
{
    private const int NightMessages = 8;

    private static readonly DateOnly Today = new(2026, 10, 28);
    private static readonly ShownPeriod Year2024 = new(AnalysisPeriod.OfYear(2024), Today);

    [Fact]
    public void Volume_EndsWithThePeriodsLastMonth_AndMarksNothingInProgress()
    {
        // Act
        var tab = new VolumeProbe(Slice(DialogKind.Private, Year2024));

        // Assert
        tab.Labels(ActivityChartGrouping.Month).Should().HaveCount(12).And.StartWith("Jan 2024").And.EndWith("Dec 2024");
        tab.Labels(ActivityChartGrouping.Quarter).Should().HaveCount(4);
        tab.Labels(ActivityChartGrouping.Year).Should().Equal("2024");
        tab.Notes(ActivityChartGrouping.Month).Should().BeEmpty();
        tab.Authors(ActivityChartGrouping.Month).Should().Be(12);
    }

    [Fact]
    public void Volume_OfAnotherPeriod_StaysAsItWas()
    {
        // Arrange — the first of January is the third month's first day; the history goes on past the night.
        var lastMonths = new ShownPeriod(AnalysisPeriod.LastThreeMonths, new DateOnly(2025, 1, 1));

        // Act
        var open = new VolumeProbe(Slice(DialogKind.Private, lastMonths));
        var allTime = new VolumeProbe(Slice(DialogKind.Private, ShownPeriod.AllTimeAsOf(lastMonths.Today)));

        // Assert
        open.Labels(ActivityChartGrouping.Month).Should().EndWith("Jan 2025");
        open.Notes(ActivityChartGrouping.Month).Should().ContainKey("Jan 2025").WhoseValue.Should().Be("in progress");
        allTime.Labels(ActivityChartGrouping.Month).Should().EndWith("Jan 2025");
    }

    [Theory]
    [InlineData(TrendPeriodGrouping.Month, 12)]
    [InlineData(TrendPeriodGrouping.Year, 1)]
    public void EveryTrend_RunsOverThePeriodsStepsAlone(TrendPeriodGrouping grouping, int steps)
    {
        // Act
        var trends = new RhythmProbe(Slice(DialogKind.Private, Year2024)).ShownTrends;

        // Assert
        trends.Summaries[grouping].Should().OnlyContain(series => series.Points.Count == steps);
        trends.Composition[grouping].Should().HaveCount(steps);
        trends.SessionTrends[grouping].Should().HaveCount(steps);
        trends.Balance[grouping].Should().HaveCount(steps);
        trends.Initiative[grouping].Should().HaveCount(steps);
        trends.ReplyTrends[grouping].Should().HaveCount(steps);
        trends.PeriodHighlights[grouping].Should().HaveCount(steps);
    }

    [Fact]
    public void ATrendTab_OfAPeriodWithMessagesOnlyInItsLastNight_HasNothingToChart()
    {
        // Arrange
        var night = new DateTime(2025, 1, 1, 1, 0, 0);
        var history = new DialogAnalysisResult(
            "c", "Chat",
            [TestMessages.Text("1", "u1", night), TestMessages.Text("2", "u2", night.AddMinutes(1)), TestMessages.Text("3", "u1", new DateTime(2025, 6, 1))],
            TestUsers.AliceAndBob(), new StatisticsConfiguration(), DialogKind.Private);
        var slice = PeriodSliceService.BuildPeriodSlice(
            history, Year2024.Period.Bounds(Today)!.Value, StatisticsSettings.Default, TestContext.Current.CancellationToken)!;

        // Act & Assert
        slice.Messages.Should().HaveCount(2);
        new RhythmProbe(new ShownSlice(slice, Year2024)).HasData.Should().BeFalse();
        new RhythmProbe(Slice(DialogKind.Private, Year2024)).HasData.Should().BeTrue();
    }

    [Fact]
    public void RhythmHeatmaps_HaveNoRowOfTheNextYear()
    {
        // Act
        var tab = new RhythmProbe(Slice(DialogKind.Private, Year2024));

        // Assert
        tab.HourRowNames.Should().Equal("2024");
        tab.WeekdayRowNames.Should().Equal("2024");
    }

    [Fact]
    public void MessageStream_EndsWithThePeriodsLastMonth() =>
        new RelationshipProbe(Slice(DialogKind.Private, Year2024)).StreamMonths
            .Should().HaveCount(12).And.StartWith(new DateOnly(2024, 1, 1)).And.EndWith(new DateOnly(2024, 12, 1));

    [Fact]
    public void Questions_EndWithThePeriodsLastMonth() =>
        new QuestionsProbe(Slice(DialogKind.Private, Year2024)).MonthNames.Should().HaveCount(12).And.EndWith("Dec 2024");

    [Fact]
    public void FollowUps_HaveNoBarOfTheNextYear() =>
        new FollowUpsProbe(Slice(DialogKind.Private, Year2024)).YearNames.Should().Equal("2024");

    [Fact]
    public void Influence_DrawsThePeriodsMonths_WhileATotalKeepsTheNight()
    {
        // Act
        var tab = new InfluenceProbe(Slice(DialogKind.Group, Year2024));

        // Assert
        tab.PointCounts.Should().NotBeEmpty().And.OnlyContain(count => count == 12);
        tab.DrawnEngagement.Should().BeLessThan(tab.TotalEngagement);
        tab.RankedTotal.Should().Be(tab.TotalEngagement);
    }

    [Fact]
    public void MatchesByMonth_LeaveOutTheNight_WhileTheListKeepsIt()
    {
        // Arrange
        var tab = new SearchProbe(Slice(DialogKind.Private, Year2024));
        IReadOnlyList<MessageViewModel> hits = [.. tab.Statistics.Messages.Select(message => new MessageViewModel(message, "Alice"))];

        // Act
        var matches = tab.TrendMatches(hits);

        // Assert
        matches.Should().HaveCount(hits.Count - NightMessages);
        matches.Should().OnlyContain(match => match.Date.Year == 2024);
        tab.TrendMatches(hits).Should().BeSameAs(matches, "the chart redraws on a new list");
    }

    private sealed record ShownSlice(DialogAnalysisResult Statistics, ShownPeriod Period);

    private static ShownSlice Slice(DialogKind kind, ShownPeriod shown)
    {
        var history = History(kind);
        return new ShownSlice(
            shown.Period.Bounds(shown.Today) is { } bounds
                ? PeriodSliceService.BuildPeriodSlice(history, bounds, StatisticsSettings.Default, TestContext.Current.CancellationToken)
                    ?? throw new InvalidOperationException("The history has messages in every shown period.")
                : history,
            shown);
    }

    // Every evening from December 2023 to 1 January 2025 a question and its answer, and past midnight of that New Year's Eve
    // eight messages more.
    private static DialogAnalysisResult History(DialogKind kind)
    {
        var messages = new List<Message>();
        for (var day = new DateTime(2023, 12, 1); day <= new DateTime(2025, 1, 1); day = day.AddDays(1))
        {
            if (day == new DateTime(2025, 1, 1))
                for (int index = 0; index < NightMessages; index++)
                    Exchange(day.AddMinutes(30 + 10 * index), index % 2);
            Exchange(day.AddHours(20), 0);
            Exchange(day.AddHours(20).AddMinutes(2), 1);
        }

        var users = kind == DialogKind.Group ? TestUsers.AliceBobCara() : TestUsers.AliceAndBob();
        return new DialogAnalysisResult("c", "Chat", messages, users, new StatisticsConfiguration(), kind);

        void Exchange(DateTime at, int author) => messages.Add(TestMessages.Text(
            (messages.Count + 1).ToString(CultureInfo.InvariantCulture), author == 0 ? "u1" : "u2", at,
            author == 0 ? "how are you?" : "fine", messages.Count == 0 ? null : messages.Count.ToString(CultureInfo.InvariantCulture)));
    }

    private sealed class VolumeProbe : VolumeTrendsTabComponent
    {
        public VolumeProbe(ShownSlice shown)
        {
            AppState = new ScopedAppState();
            Statistics = shown.Statistics;
            PageShownPeriod = shown.Period;
        }

        public IReadOnlyList<string> Labels(ActivityChartGrouping grouping)
        {
            SelectedGrouping = grouping;
            CharsSeries.Should().OnlyContain(series => series.Points.Count == MessagesSeries[0].Points.Count);
            return [.. MessagesSeries[0].Points.Select(point => point.X)];
        }

        public IReadOnlyDictionary<string, string> Notes(ActivityChartGrouping grouping)
        {
            SelectedGrouping = grouping;
            return VolumePartialPeriods.NotesByLabel;
        }

        public int Authors(ActivityChartGrouping grouping)
        {
            SelectedGrouping = grouping;
            return AuthorsSeries.Count;
        }
    }

    private sealed class RhythmProbe : RhythmTrendsTabComponent
    {
        public RhythmProbe(ShownSlice shown)
        {
            AppState = new ScopedAppState();
            Statistics = shown.Statistics;
            PageShownPeriod = shown.Period;
        }

        public new bool HasData => base.HasData;

        public TrendStatistics ShownTrends => Trends;

        public IEnumerable<string> HourRowNames => HourHeatmap.Select(row => row.Row);

        public IEnumerable<string> WeekdayRowNames => WeekdayHeatmap.Select(row => row.Row);
    }

    private sealed class RelationshipProbe : RelationshipTrendsTabComponent
    {
        public RelationshipProbe(ShownSlice shown)
        {
            AppState = new ScopedAppState();
            Statistics = shown.Statistics;
            PageShownPeriod = shown.Period;
        }

        public IEnumerable<DateOnly> StreamMonths => RiverSeries.SelectMany(band => band.MonthlyCounts.Keys).Distinct().Order();
    }

    private sealed class QuestionsProbe : QuestionsTabComponent
    {
        public QuestionsProbe(ShownSlice shown)
        {
            AppState = new ScopedAppState();
            Statistics = shown.Statistics;
            PageShownPeriod = shown.Period;
        }

        public IEnumerable<string> MonthNames => MonthlyQuestions.Select(month => month.Name);
    }

    private sealed class FollowUpsProbe : FollowUpsTabComponent
    {
        public FollowUpsProbe(ShownSlice shown)
        {
            AppState = new ScopedAppState();
            Statistics = shown.Statistics;
            PageShownPeriod = shown.Period;
        }

        public IEnumerable<string> YearNames => YearShareChart.Series[0].Points.Select(point => point.Month);
    }

    private sealed class InfluenceProbe : InfluenceTrendsTabComponent
    {
        public InfluenceProbe(ShownSlice shown)
        {
            AppState = new ScopedAppState();
            Statistics = shown.Statistics;
            PageShownPeriod = shown.Period;
        }

        public IEnumerable<int> PointCounts
        {
            get
            {
                SelectedGrouping = TrendPeriodGrouping.Month;
                return EngagementSeries.Select(series => series.Points.Count);
            }
        }

        public decimal DrawnEngagement => EngagementSeries.Sum(series => series.Points.Sum(point => point.Value ?? 0));

        public int TotalEngagement => Statistics.Influence.TotalReceivedReplies + Statistics.Influence.TotalReceivedReactions;

        public double RankedTotal => EngagementBreakdown.Rows.Sum(row => row.BarValue);
    }

    private sealed class SearchProbe : MessagesSearchingTabComponent
    {
        public SearchProbe(ShownSlice shown)
        {
            AppState = new ScopedAppState();
            Statistics = shown.Statistics;
            PageShownPeriod = shown.Period;
        }

        public IReadOnlyList<MessageViewModel> TrendMatches(IReadOnlyList<MessageViewModel> hits) => TrendMatchesOf(hits);
    }
}
