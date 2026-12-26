using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;
using static MultiMessengerAnalytics.UnitTests.Application.Charting.ApexChartAssertions;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ApexChartOptionsFactoryPeriodAxisTests
{
    [Theory]
    [InlineData(10, ActivityChartGrouping.Month, MaxPeriodLabelsFullWidth, 1)]
    [InlineData(113, ActivityChartGrouping.Month, MaxPeriodLabelsFullWidth, 12)]
    [InlineData(113, ActivityChartGrouping.Month, MaxPeriodLabelsHalfWidth, 24)]
    [InlineData(162, ActivityChartGrouping.Week, MaxPeriodLabelsFullWidth, 13)]
    [InlineData(38, ActivityChartGrouping.Quarter, MaxPeriodLabelsFullWidth, 4)]
    [InlineData(1000, ActivityChartGrouping.Day, MaxPeriodLabelsFullWidth, 91)]
    [InlineData(100, null, MaxPeriodLabelsFullWidth, 8)]
    public void PeriodLabelStep_IsTheSmallestCalendarRoundStepThatFits(
        int pointCount, ActivityChartGrouping? granularity, int maxLabels, int expectedStep)
    {
        // Act
        var step = PeriodLabelStep(pointCount, granularity, maxLabels);

        // Assert
        step.Should().Be(expectedStep);
    }

    [Fact]
    public void PeriodLabelStep_NeverLeavesMoreLabelsThanFit()
    {
        // Arrange
        ActivityChartGrouping?[] granularities = [.. Enum.GetValues<ActivityChartGrouping>().Cast<ActivityChartGrouping?>(), null];

        // Act
        var overflows =
            from granularity in granularities
            from maxLabels in new[] { MaxPeriodLabelsHalfWidth, MaxPeriodLabelsFullWidth }
            from pointCount in Enumerable.Range(1, 5000)
            where LabelCount(pointCount, PeriodLabelStep(pointCount, granularity, maxLabels)) > maxLabels
            select (granularity, maxLabels, pointCount);

        // Assert
        overflows.Should().BeEmpty();
    }

    [Fact]
    public void PeriodTickAmount_MakesApexChartsKeepEveryStepthLabel()
    {
        // Act
        var mismatches =
            from pointCount in Enumerable.Range(2, 1200)
            from step in Enumerable.Range(2, pointCount - 1)
            let tickAmount = PeriodTickAmount(pointCount, step)!.Value
            // ApexCharts: label i stays when i % Math.round(n / (tickAmount + 1)) == 0.
            where Math.Round(pointCount / (tickAmount + 1), MidpointRounding.AwayFromZero) != step
            select (pointCount, step);

        // Assert
        mismatches.Should().BeEmpty();
        PeriodTickAmount(120, 1).Should().BeNull();
    }

    [Fact]
    public void SparsePeriodLabels_StayHorizontal_AndLeaveAShortAxisWhole()
    {
        // Arrange
        var longAxis = CreateChartOptions<ChartPoint>(xAxisTitle: "Period");
        var shortAxis = CreateChartOptions<ChartPoint>(xAxisTitle: "Period");

        // Act
        UseSparsePeriodLabels(longAxis, 113, ActivityChartGrouping.Month);
        UseSparsePeriodLabels(shortAxis, 12, ActivityChartGrouping.Month);

        // Assert
        longAxis.Xaxis.Labels.Rotate.Should().Be(0);
        longAxis.Xaxis.TickAmount.Should().Be(PeriodTickAmount(113, 12));
        shortAxis.Xaxis.Labels.Rotate.Should().Be(0);
        shortAxis.Xaxis.TickAmount.Should().BeNull();
    }

    [Fact]
    public void SparseCategoryLabels_ThinOnlyAnAxisPastItsOwnLabelBudget()
    {
        // Arrange
        var crowded = CreateChartOptions<ChartPoint>(xAxisTitle: "Word length (chars)");
        var roomy = CreateChartOptions<ChartPoint>(xAxisTitle: "Word length (chars)");

        // Act
        UseSparseCategoryLabels(crowded, 120, maxLabels: 40);
        UseSparseCategoryLabels(roomy, 29, maxLabels: 40);

        // Assert
        crowded.Xaxis.Labels.Rotate.Should().Be(0);
        crowded.Xaxis.TickAmount.Should().Be(PeriodTickAmount(120, 3));
        roomy.Xaxis.Labels.Rotate.Should().Be(0);
        roomy.Xaxis.TickAmount.Should().BeNull();
    }

    [Fact]
    public void SparsePeriodLabels_TurnZoomOn_OnlyForALongTimeAxis()
    {
        // Arrange
        var months = CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period");
        var dates = CreateChartOptions<ChartPoint>(yAxisTitle: "Members", xAxisTitle: "Date");
        var lengths = CreateChartOptions<ChartPoint>(yAxisTitle: "Words", xAxisTitle: "Word length (chars)");

        // Act
        UseSparsePeriodLabels(months, 113, ActivityChartGrouping.Month);
        UseDateTimeAxis(dates, 40);
        UseSparseCategoryLabels(lengths, 120, maxLabels: 40);

        // Assert — a long axis that is not time stays without zoom.
        AssertToolbar(months, zoom: true);
        AssertToolbar(dates, zoom: true);
        AssertToolbar(lengths, zoom: false);
    }

    [Fact]
    public void SparsePeriodLabels_TurnZoomOffAgain_WhenTheSameChartSwitchesToAShortAxis()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period");
        UseSparsePeriodLabels(options, 113, ActivityChartGrouping.Month);

        // Act
        UseSparsePeriodLabels(options, ZoomablePeriodCount - 1, ActivityChartGrouping.Year);

        // Assert
        AssertToolbar(options, zoom: false);
    }
}
