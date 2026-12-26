using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;
using static MultiMessengerAnalytics.UnitTests.Application.Charting.ApexChartAssertions;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ApexChartOptionsFactoryValueAxesTests
{
    [Theory]
    [InlineData(new[] { 2.0, 2.0 }, true)]
    [InlineData(new[] { 1.0, 20.0 }, true)]
    [InlineData(new[] { 1.0, 21.0 }, false)]
    [InlineData(new[] { 0.5, 1.0 }, false)]
    [InlineData(new double[0], false)]
    public void WholeNumberTicks_OnlyForSmallIntegerValues(double[] values, bool expectUnitStep)
    {
        // Arrange
        var options = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Reactions");

        // Act
        UseWholeNumberTicks(options, values);

        // Assert
        options.Xaxis.StepSize.Should().Be(expectUnitStep ? 1 : null);
    }

    [Fact]
    public void WholeNumberValueAxis_OnColumnsWithLabelsAbove_TicksEveryCountUpToOneOverThePeak()
    {
        // Arrange
        var options = UseLabelsAboveColumns(CreateChartOptions<ChartPoint>(yAxisTitle: "Replies", xAxisTitle: "Bucket"));

        // Act
        UseWholeNumberValueAxis(options, [0, 1, 1, 0]);

        // Assert
        var yAxis = options.Yaxis[0];
        yAxis.Min.Should().Be(0);
        yAxis.Max.Should().Be(2);
        yAxis.TickAmount.Should().Be(2);
        yAxis.ForceNiceScale.Should().Be(false);
    }

    [Fact]
    public void RoundFractionalAxis_OnARankedBar_SetsTheXAxis()
    {
        // Arrange
        var options = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Betweenness");

        // Act
        UseRoundFractionalAxis(options, [0.236, 0.109]);

        // Assert
        options.Xaxis.Min.Should().Be(0);
        options.Xaxis.Max.Should().Be(0.25);
        options.Xaxis.TickAmount.Should().Be(5);
        options.Xaxis.Labels.Formatter.Should().Contain("regionalFormat.number(val, 2)");
    }

    [Fact]
    public void RoundFractionalAxis_OnALineChart_SetsTheYAxis()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Vocabulary richness", xAxisTitle: "Period");

        // Act
        UseRoundFractionalAxis(options, [0.33, 0.21]);

        // Assert
        var yAxis = options.Yaxis[0];
        yAxis.Min.Should().Be(0);
        yAxis.Max.Should().Be(0.5);
        yAxis.TickAmount.Should().Be(5);
        yAxis.ForceNiceScale.Should().BeFalse();
        yAxis.Labels.Formatter.Should().Contain("regionalFormat.number(val, 1)");
    }

    [Fact]
    public void RoundFractionalAxis_KeepsALargerRangeAsItWas()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Average message length (chars)", xAxisTitle: "Period");
        var formatter = options.Yaxis[0].Labels.Formatter;

        // Act
        UseRoundFractionalAxis(options, [74.07, 114.21]);

        // Assert
        options.Yaxis[0].Max.Should().BeNull();
        options.Yaxis[0].Labels.Formatter.Should().Be(formatter);
    }

    [Fact]
    public void DateTimeAxis_IsATimeScale_WithADatedTooltip_AndZoomOnlyForALongSeries()
    {
        // Arrange
        var few = CreateChartOptions<ChartPoint>(yAxisTitle: "Members", xAxisTitle: "Date");
        var many = CreateChartOptions<ChartPoint>(yAxisTitle: "Members", xAxisTitle: "Date");

        // Act
        UseDateTimeAxis(few, ZoomablePeriodCount - 1);
        UseDateTimeAxis(many, ZoomablePeriodCount);

        // Assert
        few.Xaxis.Type.Should().Be(XAxisType.Datetime);
        few.Xaxis.TickAmount.Should().BeNull();
        few.Tooltip.X.Formatter.Should().Contain("regionalFormat.date");
        few.Tooltip.Y.Formatter.Should().StartWith("function");
        AssertToolbar(few, zoom: false);
        AssertToolbar(many, zoom: true);
    }

    [Fact]
    public void YearValueAxis_TicksEveryFirstOfJanuary_FromTheFirstYear_WithAYearOfRoomPastTheLast()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Last message", xAxisTitle: "First message");
        var last = new DateTime(2026, 10, 18, 13, 0, 0);

        // Act
        UseYearValueAxis(options, new DateTime(2017, 3, 5), last);

        // Assert
        var axis = options.Yaxis[0];
        axis.Min.Should().Be(ChartTime.AxisMs(new DateTime(2017, 1, 1)));
        axis.Max.Should().Be(ChartTime.AxisMs(new DateTime(2028, 1, 1)));
        axis.TickAmount.Should().Be(11);
        axis.ForceNiceScale.Should().BeFalse();
        axis.Labels.Formatter.Should().Contain(ChartTime.AxisMs(last).ToString(System.Globalization.CultureInfo.InvariantCulture))
            .And.NotContain("LAST_VALUE");
        options.Tooltip.Y.Formatter.Should().Contain("regionalFormat.date");
    }

    [Fact]
    public void YearDateTimeRange_RunsFromTheFirstOfJanuary_WithTheSameYearOfRoomPastTheLast()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Last message", xAxisTitle: "First message");
        UseDateTimeAxis(options, pointCount: 3);

        // Act
        UseYearDateTimeRange(options, new DateTime(2017, 1, 12, 9, 0, 0), new DateTime(2026, 12, 9));

        // Assert
        options.Xaxis.Min.Should().Be(ChartTime.ExactAxisMs(new DateTime(2017, 1, 1)));
        options.Xaxis.Max.Should().Be(ChartTime.ExactAxisMs(new DateTime(2028, 1, 1)));
        options.Xaxis.Type.Should().Be(XAxisType.Datetime);
    }

    [Fact]
    public void CapValueAxis_EndsTheAxisAtTheCap_AndMarksOnlyThePointsAboveIt()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Median response (min)", xAxisTitle: "Period");
        (string Category, double Value)[] points = [("Jan 2020", 12), ("Feb 2020", 371.1), ("Mar 2020", 30), ("Apr 2020", 76.4)];

        // Act
        CapValueAxis(options, cap: new RoundValueAxis(30, 6, 0), points, value => $"{NumberFormat.Integer(value)} min");

        // Assert
        options.Yaxis[0].Min.Should().Be(0);
        options.Yaxis[0].Max.Should().Be(30);
        options.Yaxis[0].TickAmount.Should().Be(6, "left alone, ApexCharts splits 75 into quarters of 18.75");
        var markers = options.Annotations.Should().BeOfType<Annotations>().Subject.Points;
        markers.Select(marker => marker.X).Should().Equal("Feb 2020", "Apr 2020");
        markers.Select(marker => marker.Y).Should().AllBeOfType<double>()
            .Which.Should().OnlyContain(height => height < 30 && height > 29.9, "a marker exactly on the axis maximum is not drawn");
        markers.SelectMany(marker => marker.Label.Text).Should().Equal("▲ 371 min", "▲ 76 min");
        options.Tooltip.X.Formatter.Should().Contain("cappedAxis: true", "the script cuts the lines of a capped chart at the top of the plot");
    }

    [Fact]
    public void ScaleMode_Log_TicksOnPowersOfTen_AndAbsoluteDropsTheLogScale()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Sessions", xAxisTitle: "Messages per session");

        // Act
        ApplyScaleMode(options, DistributionScaleMode.Log, "Sessions", highest: 7);
        var logLogarithmic = options.Yaxis[0].Logarithmic;
        var logMin = options.Yaxis[0].Min;
        var logNiceScale = options.Yaxis[0].ForceNiceScale;
        ApplyScaleMode(options, DistributionScaleMode.Absolute, "Sessions", highest: 7);

        // Assert
        logLogarithmic.Should().BeTrue();
        logMin.Should().Be(1);
        logNiceScale.Should().BeTrue();
        options.Yaxis[0].Logarithmic.Should().BeFalse();
        options.Yaxis[0].Min.Should().BeNull();
        options.Yaxis[0].ForceNiceScale.Should().BeTrue("a linear count axis keeps whole steps");
    }

    // ApexCharts refuses a log scale this short, and an axis left at one would lift every column by a tick.
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(6)]
    public void ScaleMode_Log_OfAFewCounts_KeepsTheLinearAxisFromZero(int highest)
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Sessions", xAxisTitle: "Messages per session");

        // Act
        ApplyScaleMode(options, DistributionScaleMode.Log, "Sessions", highest);

        // Assert
        options.Yaxis[0].Logarithmic.Should().BeFalse();
        options.Yaxis[0].Min.Should().BeNull();
    }
}
