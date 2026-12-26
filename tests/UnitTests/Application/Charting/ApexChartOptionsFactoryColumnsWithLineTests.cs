using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ApexChartOptionsFactoryColumnsWithLineTests
{
    [Fact]
    public void ColumnsWithLine_GiveTheLineAnAxisOfItsOwnOnTheRight_AndNoStrokeToTheColumns()
    {
        // Act
        var options = CreateColumnsWithLineOptions<ParetoBar>("#bfbfbf", "#595959", "Messages", "Cumulative share %");

        // Assert
        options.Colors.Should().Equal("#bfbfbf", "#595959");
        options.Yaxis.Should().HaveCount(2);
        options.Yaxis[0].Title.Text.Should().Equal(["Messages"]);
        options.Yaxis[0].Opposite.Should().NotBe(true);
        options.Yaxis[1].Title.Text.Should().Equal(["Cumulative share %"]);
        options.Yaxis[1].Opposite.Should().BeTrue();
        options.Stroke.Width.Should().HaveCount(2).And.StartWith(0d);
        options.Tooltip.Shared.Should().BeTrue();
        options.DataLabels.Enabled.Should().BeFalse();
    }

    [Fact]
    public void ColumnsWithLine_FormatEachSeriesOfTheTooltipByItsOwnExpression()
    {
        // Act
        var options = CreateColumnsWithLineOptions<ParetoBar>(
            "#bfbfbf", "#595959", "Messages", "Cumulative share %",
            columnTooltipJs: ValueWithShareTooltipJs(1250.5), lineTooltipJs: PercentLineTooltipJs, lineAxisJs: PercentLineAxisJs);

        // Assert
        var formatter = options.Tooltip.Y.Formatter;
        formatter.Should().Contain("opts.seriesIndex === 1").And.Contain("val / 1250.5 * 100").And.Contain(PercentLineTooltipJs);
        options.Yaxis[1].Labels.Formatter.Should().Contain(PercentLineAxisJs);
    }

    [Fact]
    public void ColumnsWithLine_ShowADash_ForASeriesWithNoValueInTheSharedTooltip()
    {
        // Act
        var options = CreateColumnsWithLineOptions<ParetoBar>("#bfbfbf", "#595959", "Posts", "Average views", xAxisTitle: "Hour");

        // Assert
        options.Tooltip.Y.Formatter.Should().Contain("val === null) return '—'");
        options.Xaxis.Title.Text.Should().Equal(["Hour"]);
    }

    [Fact]
    public void HollowLineMarkers_RingTheGivenPointsOfTheLine_AndLeaveTheOthersFilled()
    {
        // Arrange
        var options = CreateColumnsWithLineOptions<ParetoBar>("#bfbfbf", "#595959", "Posts", "Average views");

        // Act
        UseHollowLineMarkers(options, [2, 7], "#595959");

        // Assert
        options.Markers.Size.Should().HaveCount(2, "the columns keep no markers and the line keeps its own");
        options.Markers.Discrete.Select(ring => (ring.SeriesIndex, ring.DataPointIndex, ring.FillColor, ring.StrokeColor))
            .Should().Equal((1, 2, "#fff", "#595959"), (1, 7, "#fff", "#595959"));
    }

    [Theory]
    [InlineData(12, null)]
    [InlineData(40, null)]
    [InlineData(41, 19.5)]
    [InlineData(120, 39d)]
    public void SlantedCategoryLabels_NameEveryColumn_UntilThereAreTooMany(int columns, double? expectedTickAmount)
    {
        // Arrange
        var options = CreateColumnsWithLineOptions<ParetoBar>("#bfbfbf", "#595959", "Messages", "Share");

        // Act
        UseSlantedCategoryLabels(options, columns);

        // Assert
        options.Xaxis.Labels.RotateAlways.Should().BeTrue();
        options.Xaxis.Labels.Rotate.Should().BeNegative();
        options.Xaxis.TickAmount.Should().Be(expectedTickAmount);
    }

    [Fact]
    public void SlantedCategoryLabels_CutALongNameWithAnEllipsis_AndTheTooltipNamesItInFull()
    {
        // Arrange
        var options = CreateColumnsWithLineOptions<ParetoBar>("#bfbfbf", "#595959", "Messages", "Share");

        // Act
        UseSlantedCategoryLabels(options, 10);

        // Assert
        options.Xaxis.Labels.Trim.Should().NotBe(true, "ApexCharts would cut the name itself, early and with \"...\"");
        options.Xaxis.Labels.Formatter.Should().Contain($"chars.length <= {SlantedLabelMaxChars}").And.Contain("'…'");
        options.Tooltip.X.Formatter.Should().Contain("series.data[opts.dataPointIndex]");
    }

    [Fact]
    public void MarkLineLevel_DrawsTheLevelOnTheLinesAxis_AndADotWhereTheLineReachesIt()
    {
        // Arrange
        var options = CreateColumnsWithLineOptions<ParetoBar>("#bfbfbf", "#595959", "Messages", "Share");

        // Act
        MarkLineLevel(options, level: 80, label: "2 of 5 members write 80%", reachedAtCategory: "Bob", reachedAtValue: 84.5);

        // Assert
        var level = options.Annotations.Yaxis.Should().ContainSingle().Subject;
        level.Y.Should().Be(80d);
        level.YAxisIndex.Should().Be(1);
        level.Label.Text.Should().Equal(["2 of 5 members write 80%"]);
        var dot = options.Annotations.Points.Should().ContainSingle().Subject;
        dot.X.Should().Be("Bob");
        dot.Y.Should().Be(84.5);
        dot.YAxisIndex.Should().Be(1);
    }

    [Fact]
    public void TotalColumnsUnderLines_GiveTheLinesTheLeftAxis_AndTheTotalARightOneOfItsOwn()
    {
        // Arrange
        var options = CreateChartOptions<ParetoBar>(yAxisTitle: "Messages", xAxisTitle: "Period");

        // Act
        UseTotalColumnsUnderLines(options, "All", ["Ann", "Bob", "Cy"], "Messages per member", "All messages", highestLineValue: 688, highestTotal: 1971);

        // Assert
        options.Yaxis.Should().HaveCount(2);
        var members = options.Yaxis[0];
        members.Opposite.Should().NotBe(true);
        members.SeriesName.Should().Equal("Ann", "Bob", "Cy");
        members.Title.Text.Should().Equal(["Messages per member"]);
        var total = options.Yaxis[TotalColumnsAxisIndex];
        total.Opposite.Should().BeTrue();
        total.SeriesName.Should().Equal("All");
        total.Title.Text.Should().Equal(["All messages"]);
        options.Yaxis.Should().OnlyContain(axis => Convert.ToDouble(axis.Min, CultureInfo.InvariantCulture) == 0 && axis.ForceNiceScale == false);
        members.TickAmount.Should().Be(total.TickAmount, "the two axes share the grid lines");
        Convert.ToDouble(members.Max, CultureInfo.InvariantCulture).Should().BeGreaterThanOrEqualTo(688);
        Convert.ToDouble(total.Max, CultureInfo.InvariantCulture).Should().BeGreaterThanOrEqualTo(1971);
        options.Stroke.Width.Should().HaveCount(4).And.StartWith(0d);
        options.Tooltip.Shared.Should().BeTrue();
        options.Legend.ClusterGroupedSeries.Should().BeFalse("ApexCharts would stack the legend in a column per axis");
    }

    [Fact]
    public void TotalColumnsUnderLines_KeepOnlyTheLeastLabelWidth_OnBothAxes()
    {
        // Arrange
        var options = ShareCursor(CreateChartOptions<ParetoBar>(yAxisTitle: "Messages", xAxisTitle: "Period"), NewCursorGroup());

        // Act
        UseTotalColumnsUnderLines(options, "All", ["Ann"], "Messages per member", "All messages", 10, 20);

        // Assert
        options.Yaxis.Should().OnlyContain(
            axis => axis.Labels.MinWidth != null && axis.Labels.MaxWidth == null,
            "with the greatest width on both axes ApexCharts cuts the left axis off");
        options.Yaxis[0].Labels.MinWidth.Should().Be(options.Yaxis[1].Labels.MinWidth);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TotalColumnsUnderLines_JoinTheColumns_OnlyWhenAsked(bool joinColumns)
    {
        // Arrange
        var options = CreateChartOptions<ParetoBar>(yAxisTitle: "Messages", xAxisTitle: "Period");

        // Act
        UseTotalColumnsUnderLines(options, "All", ["Ann"], "Per member", "All", 10, 20, joinColumns);

        // Assert
        (options.PlotOptions?.Bar?.ColumnWidth is not null).Should().Be(joinColumns);
    }
}
