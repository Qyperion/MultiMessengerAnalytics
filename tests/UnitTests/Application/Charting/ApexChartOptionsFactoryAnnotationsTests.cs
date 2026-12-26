using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ApexChartOptionsFactoryAnnotationsTests
{
    private static readonly string[] Columns = ["1", "2–5", "6–15", "16–50"];

    [Fact]
    public void MarkMedianColumn_PointsAtTheColumnFromAboveThePlot_WithoutALineDownIt()
    {
        // Arrange
        var options = UseLabelsAboveColumns(CreateChartOptions<ChartPoint>(yAxisTitle: "Sessions", xAxisTitle: "Messages per session"));

        // Act
        MarkMedianColumn(options, Columns, medianColumn: 1, median: "4 messages");

        // Assert
        var mark = options.Annotations.Xaxis.Should().ContainSingle().Subject;
        mark.X.Should().Be("2–5");
        mark.BorderWidth.Should().Be(0, "a line down the column would cross the number above it");
        mark.Label.Text.Line().Should().Be("▼ Median 4 messages");
        mark.Label.Orientation.Should().Be(Orientation.Horizontal);
        mark.Label.OffsetY.Should().BeNegative("the label sits over the plot, clear of the numbers above the columns");
    }

    [Theory]
    [InlineData(0, TextAnchor.Start, "▼ Median 4 messages")]
    [InlineData(1, TextAnchor.Start, "▼ Median 4 messages")]
    [InlineData(2, TextAnchor.End, "Median 4 messages ▼")]
    [InlineData(3, TextAnchor.End, "Median 4 messages ▼")]
    public void MarkMedianColumn_GrowsTheLabelTowardTheWiderSide_FromAPointerOverTheColumn(
        int column, TextAnchor expected, string text)
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Sessions", xAxisTitle: "Messages per session");

        // Act
        MarkMedianColumn(options, Columns, column, "4 messages");

        // Assert
        var label = options.Annotations.Xaxis.Should().ContainSingle().Subject.Label;
        label.TextAnchor.Should().Be(expected);
        label.Text.Line().Should().Be(text);
        label.OffsetX.Should().Be(expected == TextAnchor.Start ? -6 : 6, "the pointer's middle lands on the column's");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(4)]
    public void MarkMedianColumn_TakesTheMarkOff_WhenTheMedianFallsIntoNoColumn(int? column)
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Sessions", xAxisTitle: "Messages per session");
        MarkMedianColumn(options, Columns, 1, "4 messages");

        // Act
        MarkMedianColumn(options, Columns, column, "4 messages");

        // Assert
        options.Annotations.Xaxis.Should().BeEmpty();
    }

    [Fact]
    public void MarkPeak_RingsThePeriodOnTheFirstSeries_AndNamesItWithItsValue()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period");

        // Act
        MarkPeak(options, new PeriodPeak(40, "Jun 2020", 12829), periodCount: 115);

        // Assert
        var mark = options.Annotations.Points.Should().ContainSingle().Subject;
        mark.X.Should().Be("Jun 2020");
        mark.Y.Should().Be(12829);
        mark.SeriesIndex.Should().Be(0);
        mark.YAxisIndex.Should().Be(0);
        mark.Label.Text.Line().Should().StartWith("Peak · Jun 2020 · 12").And.EndWith("829");
        mark.Label.TextAnchor.Should().Be(TextAnchor.Middle);
    }

    [Fact]
    public void MarkPeak_MeasuresTheRingOnTheAxisOfTheFirstSeries_WhenThatIsNotTheFirstAxis()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period");

        // Act
        MarkPeak(options, new PeriodPeak(40, "Jun 2020", 12829), periodCount: 115, yAxisIndex: TotalColumnsAxisIndex);

        // Assert
        options.Annotations.Points.Should().ContainSingle().Which.YAxisIndex.Should().Be(TotalColumnsAxisIndex);
    }

    [Theory]
    [InlineData(0, TextAnchor.Start)]
    [InlineData(5, TextAnchor.Start)]
    [InlineData(7, TextAnchor.Middle)]
    [InlineData(107, TextAnchor.Middle)]
    [InlineData(109, TextAnchor.End)]
    [InlineData(114, TextAnchor.End)]
    public void MarkPeak_KeepsTheLabelInsideThePlot_NearEitherEndOfTheAxis(int index, TextAnchor expected)
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period");

        // Act
        MarkPeak(options, new PeriodPeak(index, "P", 10), periodCount: 115);

        // Assert
        options.Annotations.Points.Should().ContainSingle().Which.Label.TextAnchor.Should().Be(expected);
    }

    [Fact]
    public void Peak_StaysBesideTheFadedPeriodsAndTheOutliers_AndIsReplacedByTheNextOne()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period");
        List<PeriodVolume> periods = [new("P0", 7), new("P1", 120), new("P2", 300)];

        // Act
        MarkPeak(options, new PeriodPeak(1, "P1", 120), periods.Count);
        FadeLowVolumePeriods(options, periods, threshold: 50);
        CapValueAxis(options, cap: new RoundValueAxis(200, 4, 0), [("P2", 300)], value => $"{NumberFormat.Integer(value)} messages");
        MarkPeak(options, new PeriodPeak(2, "P2", 300), periods.Count);

        // Assert
        options.Annotations.Xaxis.Should().ContainSingle();
        options.Annotations.Points.Select(point => point.X).Should().BeEquivalentTo(["P2", "P2"]);
        options.Annotations.Points.Should().ContainSingle(point => point.Label.Text.Line().StartsWith("Peak"));

        MarkPeak(options, null, periods.Count);
        options.Annotations.Points.Should().ContainSingle().Which.Label.Text.Line().Should().StartWith("▲");
    }

    [Fact]
    public void PeriodPeak_IsTheEarliestOfTheBusiestPeriods()
    {
        // Act
        var peak = PeriodPeak.Of(["Jan", "Feb", "Mar", "Apr"], [3, 9, 9, 1]);

        // Assert
        peak.Should().Be(new PeriodPeak(1, "Feb", 9));
    }

    [Fact]
    public void Peak_RingsTheTallestColumnDrawn_EvenAPeriodThatIsNotComplete()
    {
        // Arrange — the history begins in the middle of its first year, which is still the busiest.
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period");

        // Act
        MarkPeak(options, PeriodPeak.Of(["2017", "2018", "2019"], [7465, 5373, 900]), periodCount: 3);

        // Assert
        var mark = options.Annotations.Points.Should().ContainSingle().Subject;
        mark.X.Should().Be("2017");
        mark.Y.Should().Be(7465);
    }

    [Fact]
    public void PeriodPeak_IsNull_WithoutTwoPeriodsOrWithoutMessages()
    {
        // Act & Assert
        PeriodPeak.Of(["Jan"], [12]).Should().BeNull();
        PeriodPeak.Of(["Jan", "Feb"], [0, 0]).Should().BeNull();
        PeriodPeak.Of([], []).Should().BeNull();
    }
}
