using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.Application.Charting;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class VolumeTrendsTabTests
{
    [Fact]
    public void Group_CumulativeSeries_FoldToTopK_LikeMessageSeries()
    {
        // Arrange
        var stats = Analyses.Group(14);

        // Act
        var tab = new VolumeTab(stats);

        // Assert
        tab.DisplayCumulativeCount.Should().BeLessThan(tab.RawCumulativeCount);
        tab.DisplayCumulativeCount.Should().BeLessThanOrEqualTo(1 + tab.ResolvedTopK);

        tab.DisplayCumulativeCount.Should().Be(tab.DisplayMessagesCount);
    }

    [Fact]
    public void Private_CumulativeSeries_KeepsEverySeries_Untouched()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var tab = new VolumeTab(stats);

        // Assert
        tab.DisplayCumulativeCount.Should().Be(tab.RawCumulativeCount);
        tab.DisplayCumulativeCount.Should().Be(tab.DisplayMessagesCount);
    }

    [Fact]
    public void Group_ShowsActiveAuthorsSeries_AndPeakLiveliness()
    {
        // Arrange
        var stats = Analyses.Group(14);

        // Act
        var tab = new VolumeTab(stats);

        // Assert
        tab.IsGroupView.Should().BeTrue();
        tab.AuthorsSeriesCount.Should().Be(tab.MessageSeriesPointCount);
        tab.HasPeak.Should().BeTrue();
        tab.Peak!.DistinctAuthors.Should().BeGreaterThan(1, "a group has several members active in its busiest period");
        tab.Peak.DistinctAuthors.Should().Be(tab.AuthorsSeriesMaxY);
    }

    [Fact]
    public void Private_HidesLiveliness_ButGettersStaySafe()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var tab = new VolumeTab(stats);

        // The markup hides this section for N=2, but the smoke suite still invokes its getters.

        // Assert
        tab.IsGroupView.Should().BeFalse();
        tab.AuthorsSeriesCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Group_Ranks_CoverOnlyTheShownMembers_InTheirColors()
    {
        // Arrange
        var stats = Analyses.Group(14);

        // Act
        var tab = new VolumeTab(stats);
        var ranks = tab.RanksOver(ActivityChartGrouping.Year);

        // Assert
        ranks.HasPlaces.Should().BeTrue("the whole mock group writes more than the low-volume threshold in a year");
        ranks.Depth.Should().BeLessThanOrEqualTo(tab.ResolvedTopK);
        ranks.Lines.Select(line => line.Name).Should().BeSubsetOf(tab.DisplayMemberNames);
        ranks.Lines.Select(line => line.Color).Should().OnlyHaveUniqueItems();
        ranks.Lines.SelectMany(line => line.Places).Where(place => place is not null).Select(place => place!.Rank)
            .Should().OnlyContain(rank => rank >= 1 && rank <= ranks.Depth);
    }

    [Theory]
    [InlineData(ActivityChartGrouping.Day, "none")]
    [InlineData(ActivityChartGrouping.Year, "one")]
    public void Group_Ranks_AreUnavailable_WithoutTwoPeriodsOfEnoughMessages(ActivityChartGrouping grouping, string shortage)
    {
        // Arrange
        var tab = new VolumeTab(Analyses.Group(14));

        // Act
        tab.RanksOver(grouping);

        // Assert
        tab.RanksUnavailable.Should().Contain($"this view has {shortage}");
    }

    [Fact]
    public void Group_Ranks_PastTheWindow_AreDrawn_AndTheReadingNamesTheWindow()
    {
        // Arrange — a busy day for every day past the window.
        int window = StatisticsDisplayConstants.Trends.RankedPeriodsWindow;
        var tab = new VolumeTab(BuildBusyDaysGroup(window + 20));

        // Act
        var ranks = tab.RanksOver(ActivityChartGrouping.Day);

        // Assert
        ranks.Periods.Should().HaveCount(window + 20);
        ranks.NeedsWindow.Should().BeTrue();
        tab.RanksUnavailable.Should().BeNull();
        tab.Reading.Should().Contain($"Showing the last {window} of {window + 20} periods");
    }

    [Fact]
    public void Group_Ranks_WithinTheWindow_SayNothingOfIt()
    {
        // Act
        var tab = new VolumeTab(BuildBusyDaysGroup(10));
        var ranks = tab.RanksOver(ActivityChartGrouping.Day);

        // Assert
        ranks.NeedsWindow.Should().BeFalse();
        tab.Reading.Should().NotContain("slider");
    }

    [Fact]
    public void Group_Race_RunsTheShownMembers_ToTheirWholeTotals()
    {
        // Arrange
        var tab = new VolumeTab(Analyses.Group(14));

        // Act
        var race = tab.RaceOver(ActivityChartGrouping.Month);

        // Assert
        race.Runners.Select(runner => runner.Name).Should().Equal(tab.DisplayMemberNames.Skip(1));
        race.Runners.Select(runner => runner.Totals[^1]).Should().Equal(tab.FinalCumulativeTotals.Skip(1));
    }

    [Fact]
    public void Private_NeverShowsTheRace_EvenWhenTheViewIsSet()
    {
        // Arrange
        var tab = new VolumeTab(Analyses.Private());

        // Act
        tab.ChooseRace();

        // Assert
        tab.RaceShown.Should().BeFalse();
    }

    [Fact]
    public void Private_NeverShowsRanks_EvenWhenTheViewIsSet()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var tab = new VolumeTab(stats);
        tab.ChooseRanks();

        // Assert
        tab.RanksShown.Should().BeFalse();
    }

    [Fact]
    public void Group_OfTenShownMembers_LosesTheDayStep_ThatItsLinesTogetherMakeTooDense()
    {
        // Arrange
        var tab = new VolumeTab(DailyChat(DialogKind.Group, authors: 12, days: 993));

        // Act
        tab.Init();

        // Assert
        tab.DrawnLines.Should().Be(1 + GroupPresentationContext.DefaultTopK);
        tab.PeriodsOf(ActivityChartGrouping.Day).Should().Be(993);
        tab.Disables(ActivityChartGrouping.Day).Should().BeTrue();
        tab.Disables(ActivityChartGrouping.Week).Should().BeFalse();
    }

    [Theory]
    [InlineData(DialogKind.Private, 999, false)]
    [InlineData(DialogKind.Private, 1001, true)]
    [InlineData(DialogKind.Group, 999, false)]
    [InlineData(DialogKind.Group, 1001, true)]
    public void ThreeLines_KeepTheDayStep_UpToAThousandDays(DialogKind kind, int days, bool disabled)
    {
        // Arrange
        var tab = new VolumeTab(DailyChat(kind, authors: 2, days));

        // Act
        tab.Init();

        // Assert
        tab.DrawnLines.Should().Be(3);
        tab.Disables(ActivityChartGrouping.Day).Should().Be(disabled);
    }

    [Fact]
    public void Group_DayStepChosen_ReadsAsTheStartingStep_WhileItsLinesMakeItTooDense()
    {
        // Arrange — a message a day: a month holds about thirty, a quarter about ninety.
        var tab = new VolumeTab(DailyChat(DialogKind.Group, authors: 12, days: 993));

        // Act
        tab.Choose(ActivityChartGrouping.Day);

        // Assert
        tab.Grouping.Should().Be(ActivityChartGrouping.Quarter);
    }

    [Fact]
    public void Opens_OnTheFinestStepWhoseTypicalPeriodIsNotFaded_UntilAnotherIsChosen()
    {
        // Arrange — two messages a day: a month holds about sixty.
        var busy = new VolumeTab(DailyChat(DialogKind.Private, authors: 2, days: 400, perDay: 2));
        var rare = new VolumeTab(DailyChat(DialogKind.Private, authors: 2, days: 400));

        // Act
        var busyStart = busy.Grouping;
        var rareStart = rare.Grouping;
        rare.Choose(ActivityChartGrouping.Month);

        // Assert
        busyStart.Should().Be(ActivityChartGrouping.Month);
        rareStart.Should().Be(ActivityChartGrouping.Quarter);
        rare.Grouping.Should().Be(ActivityChartGrouping.Month, "a step the user picked wins");
    }

    private static DialogAnalysisResult DailyChat(DialogKind kind, int authors, int days, int perDay = 1)
    {
        var ids = Enumerable.Range(1, authors).Select(index => $"u{index}").ToArray();
        var users = ids.Select(id => new User { Id = id, FirstName = id.ToUpperInvariant() }).ToList();
        var start = new DateTime(2022, 1, 3, 12, 0, 0);
        var messages = Enumerable.Range(0, days * perDay)
            .Select(index => new Message
            {
                MessageId = $"m{index + 1}",
                FromId = ids[index % ids.Length],
                Date = start.AddDays(index / perDay).AddMinutes(index % perDay),
                Text = "see you soon",
            })
            .ToList();

        return new DialogAnalysisResult("d", "Daily", messages, users, new StatisticsConfiguration(), kind);
    }

    private static DialogAnalysisResult BuildBusyDaysGroup(int days)
    {
        string[] ids = ["a", "b", "c"];
        var users = ids.Select(id => new User { Id = id, FirstName = id.ToUpperInvariant() }).ToList();
        var messages = new List<Message>();
        var start = new DateTime(2024, 1, 1, 9, 0, 0);
        for (int day = 0; day < days; day++)
        {
            for (int i = 0; i < 60; i++)
                messages.Add(new Message
                {
                    MessageId = $"m{messages.Count + 1}",
                    FromId = ids[(day + i) % ids.Length],
                    Date = start.AddDays(day).AddMinutes(5 * i),
                    Text = "see you soon",
                });
        }

        return new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MessagesPerPeriod_MarksThePeakOfTheWholeConversation_AndOnlyThere(bool group)
    {
        // Arrange
        var tab = new VolumeTab(group ? BuildBusyDaysGroup(100) : Analyses.Private());

        // Act
        tab.Init();

        // Assert
        var all = tab.WholeConversation;
        var peak = tab.MessagesMarks.Should().ContainSingle().Subject;
        peak.SeriesIndex.Should().Be(0);
        peak.YAxisIndex.Should().Be(group ? 1 : 0, "a group draws the whole conversation on the right axis");
        all.Points.Should().Contain(point => point.X == (string)peak.X && (double)point.Y == (double)peak.Y);
        peak.Label.Text.Line().Should().StartWith($"Peak · {peak.X} · ");
        tab.CharsMarks.Should().BeNullOrEmpty();
        tab.CumulativeMarks.Should().BeNullOrEmpty();
    }

    [Fact]
    public void Group_DrawsTheWholeGroupAsColumnsOnTheRightAxis_AndItsMembersAsLinesOnTheLeft()
    {
        // Arrange
        var tab = new VolumeTab(BuildBusyDaysGroup(100));

        // Act
        tab.Init();

        // Assert
        foreach (var chart in tab.VolumeCharts)
        {
            chart.SeriesTypes.Should().StartWith(ApexCharts.SeriesType.Bar);
            chart.SeriesTypes.Skip(1).Should().NotBeEmpty().And.OnlyContain(type => type == ApexCharts.SeriesType.Line);
            chart.Options.Yaxis.Should().HaveCount(2);
            chart.Options.Yaxis[0].SeriesName.Should().Equal(chart.Names.Skip(1));
            chart.Options.Yaxis[1].SeriesName.Should().Equal(chart.Names[0]);
            chart.Options.Yaxis[1].Opposite.Should().BeTrue();
            chart.Options.Colors[0].Should().Be(UserColorsPalette.AggregateColumns);
            Convert.ToDouble(chart.Options.Yaxis[0].Max, CultureInfo.InvariantCulture).Should().BeGreaterThanOrEqualTo(chart.HighestMemberValue);
            Convert.ToDouble(chart.Options.Yaxis[1].Max, CultureInfo.InvariantCulture).Should().BeGreaterThanOrEqualTo(chart.HighestTotal);
        }

        tab.VolumeCharts.Select(chart => chart.Options.PlotOptions?.Bar?.ColumnWidth is not null)
            .Should().Equal([false, false, true], "only a running total reads as one staircase");
    }

    [Fact]
    public void Group_RescalesBothAxes_ForAnotherGranularity()
    {
        // Arrange
        var tab = new VolumeTab(BuildBusyDaysGroup(100));
        tab.Init();
        double monthly = Convert.ToDouble(tab.VolumeCharts[0].Options.Yaxis[1].Max, CultureInfo.InvariantCulture);

        // Act
        tab.RanksOver(ActivityChartGrouping.Day);

        // Assert
        Convert.ToDouble(tab.VolumeCharts[0].Options.Yaxis[1].Max, CultureInfo.InvariantCulture).Should().BeLessThan(monthly);
    }

    [Fact]
    public void Private_KeepsThreeLinesOnOneAxis()
    {
        // Arrange
        var tab = new VolumeTab(Analyses.Private());

        // Act
        tab.Init();

        // Assert
        foreach (var chart in tab.VolumeCharts)
        {
            chart.SeriesTypes.Should().OnlyContain(type => type == ApexCharts.SeriesType.Line);
            chart.Options.Yaxis.Should().ContainSingle().Which.Opposite.Should().NotBe(true);
            chart.Options.Colors.Should().Equal(UserColorsPalette.Aggregate, UserColorsPalette.Primary, UserColorsPalette.Secondary);
            chart.Options.PlotOptions.Should().BeNull();
        }
    }

    [Fact]
    public void EveryCount_IsMeasuredFromZero()
    {
        // Act
        var tab = new VolumeTab(Analyses.Private());

        // Assert
        tab.VolumeCharts.Select(chart => chart.Options.Yaxis[0].Min).Append(tab.AuthorsAxisStart).Should().AllBeEquivalentTo(0);
    }

    [Fact]
    public void LineCharts_ShareOneCursorGroup_ThatAnotherTabDoesNotJoin()
    {
        // Arrange
        var first = new VolumeTab(Analyses.Private());
        var second = new VolumeTab(Analyses.Private());

        // Act
        first.Init();
        second.Init();

        // Assert
        first.CursorGroups.Should().HaveCount(3).And.OnlyContain(name => name == first.CursorGroups[0] && name != null);
        second.CursorGroups[0].Should().NotBe(first.CursorGroups[0]);
        first.AuthorsGroup.Should().BeNull("columns are not paired with lines");
    }

    private sealed class VolumeTab : VolumeTrendsTabComponent
    {
        public VolumeTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public void Init() => OnParametersSet();

        public int DrawnLines => DisplayMessagesSeries.Count;

        public int PeriodsOf(ActivityChartGrouping grouping) => PointCount(grouping);

        public bool Disables(ActivityChartGrouping grouping) => IsGroupingDisabled(grouping);

        public void Choose(ActivityChartGrouping grouping) => SelectedGrouping = grouping;

        public ActivityChartGrouping Grouping => SelectedGrouping;

        public ChartSeries WholeConversation => DisplayMessagesSeries[0];

        public IReadOnlyList<VolumeChart> VolumeCharts =>
        [
            Chart(MessagesOptions, DisplayMessagesSeries),
            Chart(CharsOptions, DisplayCharsSeries),
            Chart(CumulativeOptions, DisplayCumulativeSeries),
        ];

        private VolumeChart Chart(ApexCharts.ApexChartOptions<ChartPoint> options, IReadOnlyList<ChartSeries> shown) => new(
            options,
            [.. shown.Select(series => series.DisplayName)],
            [.. shown.Select(series => SeriesTypeOf(shown, series))],
            (double)shown.Skip(1).SelectMany(series => series.Points).Max(point => point.Y),
            (double)shown[0].Points.Max(point => point.Y));

        public List<ApexCharts.AnnotationsPoint>? MessagesMarks => MessagesOptions.Annotations?.Points;

        public List<ApexCharts.AnnotationsPoint>? CharsMarks => CharsOptions.Annotations?.Points;

        public List<ApexCharts.AnnotationsPoint>? CumulativeMarks => CumulativeOptions.Annotations?.Points;

        public IReadOnlyList<string?> CursorGroups =>
            [MessagesOptions.Chart.Group, CharsOptions.Chart.Group, CumulativeOptions.Chart.Group];

        public string? AuthorsGroup => AuthorsOptions.Chart.Group;

        public object? AuthorsAxisStart => AuthorsOptions.Yaxis[0].Min;

        public PeriodRanks RanksOver(ActivityChartGrouping grouping)
        {
            SelectedGrouping = grouping;
            return PeriodRanks;
        }

        public IEnumerable<string> DisplayMemberNames => DisplayMessagesSeries.Select(series => series.DisplayName);

        public void ChooseRanks() => MessagesView = MessagesPerPeriodView.Ranks;

        public bool RanksShown => ShowsRanks;

        public string? RanksUnavailable => RanksUnavailableText;

        public string Reading => RanksReading;

        public MemberRace RaceOver(ActivityChartGrouping grouping)
        {
            SelectedGrouping = grouping;
            return MemberRace;
        }

        public IEnumerable<long> FinalCumulativeTotals => DisplayCumulativeSeries.Select(series => (long)series.Points[^1].Y);

        public void ChooseRace() => CumulativeView = CumulativeMessagesView.Race;

        public bool RaceShown => ShowsRace;

        public int ResolvedTopK => TopK;
        public int DisplayCumulativeCount => DisplayCumulativeSeries.Count;
        public int DisplayMessagesCount => DisplayMessagesSeries.Count;
        public int RawCumulativeCount => CumulativeSeries.Count;

        public bool IsGroupView => IsGroup;
        public int AuthorsSeriesCount => AuthorsSeries.Count;
        public int AuthorsSeriesMaxY => (int)AuthorsSeries.Max(point => point.Y);
        public int MessageSeriesPointCount => MessagesSeries.First().Points.Count;
        public bool HasPeak => HasAuthorsPeak;
        public ActiveAuthorsPoint? Peak => AuthorsPeak;
    }

    private sealed record VolumeChart(
        ApexCharts.ApexChartOptions<ChartPoint> Options,
        IReadOnlyList<string> Names,
        IReadOnlyList<ApexCharts.SeriesType> SeriesTypes,
        double HighestMemberValue,
        double HighestTotal);
}
