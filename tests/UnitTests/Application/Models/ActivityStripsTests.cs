using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ActivityStripsTests
{
    [Fact]
    public void Of_PutsTheEarliestComerOnTop_AndKeepsTheGivenOrderOnTheSameDay()
    {
        // Act
        var strips = ActivityStrips.Of(ActivityChartGrouping.Month, Months(2024, 1, 3),
        [
            Row("Late", new DateTime(2024, 3, 5), 0, 0, 4),
            Row("Busiest", new DateTime(2024, 1, 2), 9, 9, 9),
            Row("Quieter", new DateTime(2024, 1, 2), 1, 0, 0),
        ]);

        // Assert
        strips.Rows.Select(row => row.Name).Should().Equal("Busiest", "Quieter", "Late");
    }

    [Fact]
    public void Of_WritesACellPerPeriod_NamedAsThePeriod_WithAZeroWhereNothingWasWritten()
    {
        // Act
        var strips = ActivityStrips.Of(ActivityChartGrouping.Month, Months(2023, 12, 3), [Row("A", new DateTime(2023, 12, 1), 5, 0, 2)]);

        // Assert
        strips.Periods.Should().Equal("Dec 2023", "Jan 2024", "Feb 2024");
        strips.Rows[0].Cells.Should().Equal(
            new ActivityStripCell("Dec 2023", 5), new ActivityStripCell("Jan 2024", 0), new ActivityStripCell("Feb 2024", 2));
    }

    [Fact]
    public void Of_NamesAYearWhereItBegins_AndLeavesAShortFirstYearUnnamed()
    {
        // Act
        var months = ActivityStrips.Of(ActivityChartGrouping.Month, Months(2023, 11, 4), []);
        var quarters = ActivityStrips.Of(ActivityChartGrouping.Quarter, Quarters(2023, 3, 4), []);
        var lastQuarterFirst = ActivityStrips.Of(ActivityChartGrouping.Quarter, Quarters(2023, 4, 3), []);

        // Assert
        months.AxisLabels.Should().Equal("", "", "2024", "");
        quarters.AxisLabels.Should().Equal("2023", "", "2024", "");
        lastQuarterFirst.AxisLabels.Should().Equal("", "2024", "");
    }

    [Theory]
    [InlineData(1800, new[] { 1, 5, 20, 100, 500 }, new[] { "1–4", "5–19", "20–99", "100–499", "500+" })]
    [InlineData(620, new[] { 1, 5, 10, 50, 200 }, new[] { "1–4", "5–9", "10–49", "50–199", "200+" })]
    [InlineData(40, new[] { 1, 2, 5, 10, 20 }, new[] { "1", "2–4", "5–9", "10–19", "20+" })]
    [InlineData(6, new[] { 1, 2, 5 }, new[] { "1", "2–4", "5+" })]
    [InlineData(2, new[] { 1, 2 }, new[] { "1", "2" })]
    [InlineData(1, new[] { 1 }, new[] { "1" })]
    public void RangesFor_StartEachRangeAtARoundNumber_AboutEvenlyByRatio(int busiestCell, int[] starts, string[] labels)
    {
        // Act
        var ranges = ActivityStrips.RangesFor(busiestCell);

        // Assert
        ranges.Select(range => range.From).Should().Equal(starts);
        ranges.Select(range => range.Label).Should().Equal(labels);
        ranges[^1].To.Should().Be(busiestCell);
        ranges.Zip(ranges.Skip(1)).Should().OnlyContain(pair => pair.First.To + 1 == pair.Second.From);
    }

    [Fact]
    public void RangesFor_GoFromThePalestShadeToTheDarkest_HoweverManyThereAre()
    {
        // Act
        var five = ActivityStrips.RangesFor(1800);
        var three = ActivityStrips.RangesFor(6);
        var one = ActivityStrips.RangesFor(1);

        // Assert
        var scale = HeatmapPalette.ScaleOnBlank;
        five.Select(range => range.Color).Should().Equal(scale);
        three.Select(range => range.Color).Should().Equal(scale[0], scale[2], scale[4]);
        one.Select(range => range.Color).Should().Equal(scale[2]);
    }

    [Fact]
    public void RangesFor_WithoutAMessage_HasNoRange()
    {
        // Act & Assert
        ActivityStrips.RangesFor(0).Should().BeEmpty();
    }

    [Fact]
    public void GroupingFor_TurnsToQuarters_PastTheMonthsThatFitThePlot()
    {
        // Act & Assert
        ActivityStrips.GroupingFor(ActivityStrips.MaxMonthColumns).Should().Be(ActivityChartGrouping.Month);
        ActivityStrips.GroupingFor(ActivityStrips.MaxMonthColumns + 1).Should().Be(ActivityChartGrouping.Quarter);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void HasEnoughPeriods_FromThreePeriodsOn(int monthCount, bool expected)
    {
        // Act
        var strips = ActivityStrips.Of(
            ActivityChartGrouping.Month, Months(2024, 1, monthCount), [Row("A", new DateTime(2024, 1, 1), [.. Enumerable.Repeat(1, monthCount)])]);

        // Assert
        strips.HasEnoughPeriods.Should().Be(expected);
    }

    [Fact]
    public void HasEnoughPeriods_WithoutARow_IsFalse()
    {
        // Act & Assert
        ActivityStrips.Of(ActivityChartGrouping.Month, Months(2024, 1, 6), []).HasEnoughPeriods.Should().BeFalse();
    }

    [Fact]
    public void Options_ColorACellByItsRange_LeaveAnEmptyOneBlank_AndWriteNoNumbers()
    {
        // Arrange
        var strips = ActivityStrips.Of(ActivityChartGrouping.Month, Months(2024, 1, 3), [Row("A", new DateTime(2024, 1, 1), 1, 0, 40)]);

        // Act
        var options = CreateActivityStripsOptions<ActivityStripCell>(strips);

        // Assert
        var heatmap = options.PlotOptions.Heatmap;
        heatmap.EnableShades.Should().BeFalse();
        heatmap.ColorScale.Ranges.Select(range => (range.From, range.To, range.Name)).Should().Equal(
            strips.Ranges.Select(range => ((double?)range.From, (double?)range.To, range.Label)));
        heatmap.ColorScale.Ranges.Min(range => range.From).Should().Be(1, "a zero falls outside every range and takes the series color");
        options.Colors.Should().Equal(ChartNeutrals.Background);
        options.DataLabels.Enabled.Should().BeFalse();
        options.Legend.OnItemClick.ToggleDataSeries.Should().BeFalse();
    }

    [Fact]
    public void Options_NameOnlyTheYearsOnTheAxis()
    {
        // Arrange
        var strips = ActivityStrips.Of(ActivityChartGrouping.Month, Months(2023, 11, 4), []);

        // Act
        var options = CreateActivityStripsOptions<ActivityStripCell>(strips);

        // Assert
        options.Xaxis.Labels.Formatter.Should().Contain("""{"Jan 2024":"2024"}""");
    }

    [Fact]
    public void Height_GrowsWithTheRows()
    {
        // Act & Assert
        (ActivityStripsHeight(11) - ActivityStripsHeight(10)).Should().Be(ActivityStripsHeight(2) - ActivityStripsHeight(1));
        ActivityStripsHeight(10).Should().BeGreaterThan(ActivityStripsHeight(1));
    }

    private static ActivityStripSource Row(string name, DateTime firstDay, params int[] counts) => new(name, firstDay, counts);

    private static List<DateTime> Months(int year, int month, int count) =>
        [.. Enumerable.Range(0, count).Select(index => new DateTime(year, month, 1).AddMonths(index))];

    private static List<DateTime> Quarters(int year, int quarter, int count) =>
        [.. Enumerable.Range(0, count).Select(index => new DateTime(year, (quarter - 1) * 3 + 1, 1).AddMonths(index * 3))];
}
