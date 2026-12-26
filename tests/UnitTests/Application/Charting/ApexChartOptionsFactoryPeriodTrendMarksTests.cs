using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ApexChartOptionsFactoryPeriodTrendMarksTests
{
    [Fact]
    public void VolumeStrip_KeepsNoToolbar_EvenOverALongAxis()
    {
        // Arrange
        var strip = CreateVolumeStripOptions();

        // Act
        UseSparsePeriodLabels(strip, 113, ActivityChartGrouping.Month);

        // Assert
        strip.Chart.Toolbar.Should().BeOfType<Toolbar>().Which.Show.Should().BeFalse();
        strip.Chart.Zoom.Should().BeOfType<Zoom>().Which.Enabled.Should().BeFalse();
    }

    // From the least month of a steady chat, that month would read as an empty one.
    [Fact]
    public void VolumeStrip_StartsAtZero() =>
        CreateVolumeStripOptions().Yaxis.Should().ContainSingle().Which.Min.Should().Be(0);

    [Fact]
    public void LowVolumeRuns_GroupConsecutiveThinPeriods_SilentOnesIncluded()
    {
        // Arrange
        var periods = Periods(120, 5, 0, 49, 50, 300, 18, 400, 7);

        // Act
        var runs = LowVolumeRuns(periods, threshold: 50);

        // Assert
        runs.Should().Equal((1, 3), (6, 6), (8, 8));
    }

    [Fact]
    public void LowVolumeRuns_AreEmpty_WhenEveryPeriodReachesTheThreshold()
    {
        // Act & Assert
        LowVolumeRuns(Periods(50, 51, 900), threshold: 50).Should().BeEmpty();
        LowVolumeRuns([], threshold: 50).Should().BeEmpty();
    }

    [Fact]
    public void FadeLowVolumePeriods_CoversEachThinRun_FromThePointBeforeItToThePointAfter()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Share %", xAxisTitle: "Period");
        var periods = Periods(7, 120, 5, 12, 300, 400, 9);

        // Act
        FadeLowVolumePeriods(options, periods, threshold: 50);

        // Assert — a run at either end of the axis stops at the axis.
        var bands = options.Annotations.Should().BeOfType<Annotations>().Subject.Xaxis;
        bands.Select(band => (band.X, band.X2)).Should().Equal(
            ("P0", "P1"),
            ("P1", "P4"),
            ("P5", "P6"));
        bands.Should().OnlyContain(band => band.FillColor == ChartNeutrals.Background && band.Opacity > 0.5 && band.Opacity < 1);
    }

    [Fact]
    public void FadeLowVolumePeriods_DrawsNoBand_OverAChartWithoutThinPeriods()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Share %", xAxisTitle: "Period");

        // Act
        FadeLowVolumePeriods(options, Periods(80, 120, 300), threshold: 50);

        // Assert
        options.Annotations.Should().BeOfType<Annotations>().Which.Xaxis.Should().BeEmpty();
    }

    [Fact]
    public void MarkIsolatedPoints_MarksOnlyTheLonePoints_InTheLineColor()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Median response (min)", xAxisTitle: "Period");

        // Act
        MarkIsolatedPoints(options, [4, 6, null, 9, null, 3, 5], UserColorsPalette.Primary);

        // Assert — no general marker size: the connected stretches stay a bare line.
        var markers = options.Markers.Should().BeOfType<Markers>().Subject;
        markers.Size.Should().BeNull();
        var marker = markers.Discrete.Should().ContainSingle().Subject;
        marker.SeriesIndex.Should().Be(0);
        marker.DataPointIndex.Should().Be(3);
        marker.FillColor.Should().Be(UserColorsPalette.Primary);
    }

    [Fact]
    public void MarkIsolatedPoints_OfSeveralLines_MarksEachLinesLonePoints_InItsColor()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Average message length (chars)", xAxisTitle: "Period");

        // Act
        MarkIsolatedPoints(options, [([4, 6, 7], "#111111"), ([null, 5, null, 8, 9], "#222222")]);

        // Assert
        var marker = options.Markers.Discrete.Should().ContainSingle().Subject;
        marker.SeriesIndex.Should().Be(1);
        marker.DataPointIndex.Should().Be(1);
        marker.FillColor.Should().Be("#222222");
    }

    [Fact]
    public void VolumeStrip_SharesItsAxisLabelWidth_WithTheChartAboveIt()
    {
        // Arrange
        var chart = CreateChartOptions<ChartPoint>(yAxisTitle: "Share %", xAxisTitle: "Period");

        // Act
        AlignWithVolumeStrip(chart);
        var strip = CreateVolumeStripOptions();

        // Assert
        chart.Yaxis[0].Labels.MinWidth.Should().NotBeNull().And.Be(chart.Yaxis[0].Labels.MaxWidth);
        strip.Yaxis[0].Labels.MinWidth.Should().Be(chart.Yaxis[0].Labels.MinWidth);
        strip.Yaxis[0].Labels.MaxWidth.Should().Be(chart.Yaxis[0].Labels.MaxWidth);
        strip.Xaxis.Labels.Show.Should().NotBe(false, "the plot's right edge depends on the labels, so they are laid out");
        strip.Xaxis.Labels.Style.Should().BeOfType<AxisLabelStyle>().Which.Colors.Should().NotBeNull("but drawn invisibly");
        strip.Legend.Should().BeOfType<Legend>().Which.Show.Should().BeFalse();
    }

    [Fact]
    public void PeriodRows_EndAtTheSameX_AndShareOneTooltip()
    {
        // Act
        var upper = CreatePeriodRowOptions<ChartPoint>(UserColorsPalette.Primary, "rows", 113, ActivityChartGrouping.Month, namesPeriods: false);
        var bottom = CreatePeriodRowOptions<ChartPoint>(UserColorsPalette.Secondary, "rows", 113, ActivityChartGrouping.Month, namesPeriods: true);

        // Assert
        upper.Chart.Group.Should().Be("rows").And.Be(bottom.Chart.Group);
        upper.Yaxis[0].Labels.MinWidth.Should().NotBeNull().And.Be(upper.Yaxis[0].Labels.MaxWidth).And.Be(bottom.Yaxis[0].Labels.MinWidth);
        upper.Xaxis.TickAmount.Should().NotBeNull().And.Be(bottom.Xaxis.TickAmount);
        upper.Xaxis.Labels.Show.Should().NotBe(false, "the plot's right edge depends on the labels, so they are laid out");
        upper.Xaxis.Labels.Style.Should().BeOfType<AxisLabelStyle>().Which.Colors.Should().NotBeNull("but drawn invisibly");
        bottom.Xaxis.Labels.Style.Should().BeNull();
    }

    [Fact]
    public void PeriodRow_KeepsItsOwnScaleFromZero_WithoutToolbarOrLegend()
    {
        // Act
        var row = CreatePeriodRowOptions<ChartPoint>(UserColorsPalette.Primary, "rows", 113, ActivityChartGrouping.Month, namesPeriods: true);

        // Assert
        row.Yaxis.Should().ContainSingle().Which.Min.Should().Be(0);
        row.Yaxis[0].Max.Should().BeNull();
        row.Colors.Should().Equal(UserColorsPalette.Primary);
        row.Chart.Toolbar.Should().BeOfType<Toolbar>().Which.Show.Should().BeFalse();
        row.Chart.Zoom.Should().BeOfType<Zoom>().Which.Enabled.Should().BeFalse();
        row.Legend.Should().BeOfType<Legend>().Which.Show.Should().BeFalse();
    }

    [Fact]
    public void PeriodRowHeight_GivesTheRowThatNamesThePeriods_TheirBand() =>
        PeriodRowHeight(namesPeriods: true).Should().BeGreaterThan(PeriodRowHeight(namesPeriods: false));

    [Fact]
    public void ShareCursor_PutsTheChartInTheGroup_OnTheVolumeStripsAxisWidth()
    {
        // Arrange
        var chart = CreateChartOptions<ChartPoint>(yAxisTitle: "Chars", xAxisTitle: "Period");
        var strip = CreateVolumeStripOptions();
        string group = NewCursorGroup();

        // Act
        ShareCursor(chart, group);
        ShareCursor(strip, group);

        // Assert — the cursor is carried over by pixel, so the plots must start at the same x.
        chart.Chart.Group.Should().Be(group).And.Be(strip.Chart.Group);
        chart.Yaxis[0].Labels.MinWidth.Should().NotBeNull().And.Be(chart.Yaxis[0].Labels.MaxWidth).And.Be(strip.Yaxis[0].Labels.MinWidth);
        chart.Yaxis[0].Labels.Formatter.Should().NotBeNull("the axis keeps its number format");
    }

    [Fact]
    public void NewCursorGroup_IsItsOwn_ForEveryComponent() =>
        NewCursorGroup().Should().NotBe(NewCursorGroup());

    [Fact]
    public void ChartWithoutASharedCursor_BelongsToNoGroup() =>
        CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period").Chart.Group.Should().BeNull();

    [Fact]
    public void MarksOfDifferentKinds_AddUpOnOneChart_AndARepeatedMarkReplacesOnlyItsOwn()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Median response (min)", xAxisTitle: "Period");
        var periods = Periods(7, 120, 300);
        options.Yaxis.Add(new YAxis());

        // Act
        FadeLowVolumePeriods(options, periods, threshold: 50);
        CapValueAxis(options, cap: new RoundValueAxis(30, 6, 0), [("P1", 12), ("P2", 95)], value => $"{NumberFormat.Integer(value)} min");
        MarkLineLevel(options, level: 80, label: "level", reachedAtCategory: "P1", reachedAtValue: 84.5);
        FadeLowVolumePeriods(options, Periods(7, 9, 300, 4), threshold: 50);

        // Assert
        options.Annotations.Xaxis.Select(band => (band.X, band.X2)).Should().Equal(("P0", "P2"), ("P2", "P3"));
        options.Annotations.Yaxis.Should().ContainSingle();
        options.Annotations.Points.Select(point => point.X).Should().Equal("P2", "P1");
        options.Annotations.Xaxis.Select(band => band.Id).Should().OnlyHaveUniqueItems().And.NotContainNulls();
        options.Annotations.Points.Select(point => point.Id).Should().OnlyHaveUniqueItems().And.NotContainNulls();
    }

    private static List<PeriodVolume> Periods(params int[] messages) =>
        messages.Select((count, index) => new PeriodVolume($"P{index}", count)).ToList();
}
