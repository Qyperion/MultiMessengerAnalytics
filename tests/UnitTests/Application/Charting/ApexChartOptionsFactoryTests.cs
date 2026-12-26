using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;
using static MultiMessengerAnalytics.UnitTests.Application.Charting.ApexChartAssertions;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ApexChartOptionsFactoryTests
{
    [Fact]
    public void Legend_SitsUnderAnAxisChart_AndRightOfACircularOne()
    {
        // Act
        ApexChartOptions<ChartPoint>[] axisCharts =
        [
            CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period", stacked: true),
            CreateChartOptions<ChartPoint>(yAxisTitle: "Member", xAxisTitle: "Count", horizontalBar: true),
            CreateMarkedLineChartOptions<ChartPoint>("Messages", "Month"),
        ];
        ApexChartOptions<ChartPoint>[] circularCharts =
        [
            CreateCircularChartOptions<ChartPoint>([UserColorsPalette.Primary]),
            CreateRadarChartOptions<ChartPoint>([UserColorsPalette.Primary]),
        ];

        // Assert
        axisCharts.Should().AllSatisfy(chart => chart.Legend.Position.Should().Be(LegendPosition.Bottom));
        circularCharts.Should().AllSatisfy(chart => chart.Legend.Position.Should().Be(LegendPosition.Right));
    }

    [Fact]
    public void Donut_NamesWhatItsSlicesAddUpTo_InItsHole()
    {
        // Act
        var donut = CreateCircularChartOptions<ChartPoint>([UserColorsPalette.Primary], donutTotalLabel: "Media files");

        // Assert
        var center = donut.PlotOptions.Pie.Donut.Labels;
        center.Show.Should().BeTrue();
        center.Total.Show.Should().BeTrue();
        center.Total.Label.Should().Be("Media files");
        center.Total.ShowAlways.Should().BeTrue("a clicked slice would otherwise keep its own count there");
        center.Total.Formatter.Should().Contain("regionalFormat");
        donut.Legend.OnItemClick.ToggleDataSeries.Should().BeFalse("a hidden slice would change the sum");
    }

    [Fact]
    public void CircularChart_KeepsItsHoleEmpty_UnlessTheSumIsNamed() =>
        CreateCircularChartOptions<ChartPoint>([UserColorsPalette.Primary]).PlotOptions.Should().BeNull();

    [Fact]
    public void Lines_RunStraightFromOneValueToTheNext()
    {
        // Act
        ApexChartOptions<ChartPoint>[] charts =
        [
            CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period"),
            CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period", stacked: true),
            CreateMarkedLineChartOptions<ChartPoint>("Messages", "Month"),
        ];

        // Assert
        charts.Should().AllSatisfy(chart => chart.Stroke.Curve.Should().Equal(Curve.Straight));
    }

    [Fact]
    public void Heatmap_ShadesEveryRowOnItsOwnScale_OnlyWhenAsked()
    {
        // Act
        var shared = CreateHeatmapOptions<GroupBreakdownRow>();
        var ownScale = CreateHeatmapOptions<GroupBreakdownRow>(rowsOnOwnScale: true);

        // Assert
        shared.PlotOptions?.Heatmap?.Distributed.Should().NotBe(true);
        ownScale.PlotOptions.Should().BeOfType<PlotOptions>().Subject.Heatmap
            .Should().BeOfType<PlotOptionsHeatmap>().Which.Distributed.Should().BeTrue();
    }

    [Fact]
    public void Heatmap_TakesItsValueFormatters_AndHidesItsLegend_OnlyWhenAsked()
    {
        // Act
        var plain = CreateHeatmapOptions<GroupBreakdownRow>();
        var own = CreateHeatmapOptions<GroupBreakdownRow>(
            showDataLabels: false, valueFormatterJs: ("function label(val) {}", "function tip(val) {}"), showLegend: false);

        // Assert
        plain.DataLabels.Enabled.Should().BeTrue();
        plain.Legend.Show.Should().NotBe(false);
        own.DataLabels.Enabled.Should().BeFalse();
        own.DataLabels.Formatter.Should().Be("function label(val) {}");
        own.Tooltip.Y.Formatter.Should().Be("function tip(val) {}");
        own.Legend.Show.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, 144)]
    [InlineData(1, 144)]
    [InlineData(3, 212)]
    [InlineData(10, 450)]
    public void HeatmapHeight_GivesEveryRowAPitch_AndKeepsRoomForOneRow(int rows, int expected)
    {
        // Act
        var height = HeatmapChartHeight(rows);

        // Assert
        height.Should().Be(expected);
    }

    [Fact]
    public void PercentChart_EndsItsAxisAtAHundred_StackedOrNot()
    {
        // Act
        var single = CreatePercentChartOptions<ChartPoint>([UserColorsPalette.Primary], "Share %");
        var stacked = CreatePercentChartOptions<ChartPoint>([UserColorsPalette.Primary], "Initiative share %", xAxisTitle: "Month", stacked: true);

        // Assert
        single.Yaxis[0].Max.Should().Be(100);
        single.Chart.Stacked.Should().BeFalse();
        stacked.Yaxis[0].Max.Should().Be(100);
        stacked.Chart.Stacked.Should().BeTrue();
        stacked.Xaxis.Title.Text.Should().Equal(["Month"]);
        stacked.Tooltip.Y.Formatter.Should().Be(single.Tooltip.Y.Formatter);
    }

    [Fact]
    public void HundredPercentAxis_StartsAtZero_OnlyWhenAsked()
    {
        // Act
        var capped = UseHundredPercentAxis(CreateChartOptions<ChartPoint>(yAxisTitle: "Share %", xAxisTitle: "Period"));
        var fromZero = UseHundredPercentAxis(CreateChartOptions<ChartPoint>(yAxisTitle: "Balance score %", xAxisTitle: "Period"), fromZero: true);

        // Assert
        capped.Yaxis[0].Min.Should().BeNull();
        capped.Yaxis[0].Max.Should().Be(100);
        fromZero.Yaxis[0].Min.Should().Be(0);
        fromZero.Yaxis[0].Max.Should().Be(100);
    }

    [Fact]
    public void PercentAxisAndTooltip_BothWriteThePercentSign()
    {
        // Act
        var options = UsePercentAxisAndTooltip(CreateChartOptions<ChartPoint>(yAxisTitle: "Share of own messages", xAxisTitle: "Hour"));

        // Assert
        options.Yaxis[0].Labels.Formatter.Should().Contain("regionalFormat.number(val, val % 1 === 0 ? 0 : 1) + '%'");
        options.Tooltip.Y.Formatter.Should().Contain("regionalFormat.numberFloored(val, 2) + '%'");
    }

    [Fact]
    public void HorizontalBar_FormatsItsValueAxis_WhichRunsAlongX()
    {
        // Act
        var ranked = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Messages");
        var horizontal = CreateChartOptions<GroupBreakdownRow>(yAxisTitle: "User", xAxisTitle: "Count", horizontalBar: true);
        var vertical = CreateChartOptions<GroupBreakdownRow>(yAxisTitle: "Count", xAxisTitle: "Member");

        // Assert
        ranked.Xaxis.Labels.Formatter.Should().Contain("regionalFormat.number");
        horizontal.Xaxis.Labels.Formatter.Should().Contain("regionalFormat.number");
        vertical.Xaxis.Labels.Should().BeNull("a vertical chart's X axis carries category names");
    }

    [Fact]
    public void Tooltip_ShowsAFractionWithTwoDecimals_LikeAnAverage()
    {
        // Act
        var options = CreateChartOptions<GroupBreakdownRow>(yAxisTitle: "Count", xAxisTitle: "Member");

        // Assert
        options.Tooltip.Y.Formatter.Should().Contain("regionalFormat.tooltipValue(val)");
    }

    [Fact]
    public void ShareTooltips_WriteThePercentSign_ToTheDecimalsTheSharesAreRoundedTo()
    {
        // Act
        var oneDecimal = CreatePercentChartOptions<ChartPoint>([UserColorsPalette.Primary], "Share %");
        var twoDecimals = WithShareTooltip(CreateChartOptions<ChartPoint>(yAxisTitle: "Messages %", xAxisTitle: "Message length"));

        // Assert
        oneDecimal.Tooltip.Y.Formatter.Should().Contain("regionalFormat.numberUpToFloored(val, 1) + '%'");
        twoDecimals.Tooltip.Y.Formatter.Should().Contain("regionalFormat.tooltipValue(val) + '%'");
    }

    [Fact]
    public void EveryAxisChart_OffersTheDownloadMenu_AndNoZoomByDefault()
    {
        // Act
        ApexChartOptions<ChartPoint>[] charts =
        [
            CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Message length"),
            CreateRankedBarOptions<ChartPoint>([UserColorsPalette.Primary], "Member", "Messages"),
            CreateHeatmapOptions<ChartPoint>(),
            CreateMarkedLineChartOptions<ChartPoint>("Messages", "Hour"),
        ];

        // Assert
        foreach (var chart in charts)
        {
            AssertToolbar(chart, zoom: false);
        }
    }

    [Fact]
    public void ChartsWithoutAxes_HaveNoToolbar()
    {
        // Act
        var pie = CreateCircularChartOptions<ChartPoint>([UserColorsPalette.Primary, UserColorsPalette.Secondary]);

        // Assert — set explicitly: ApexCharts draws the download menu over a pie as soon as a toolbar is configured.
        pie.Chart.Toolbar.Should().BeOfType<Toolbar>().Which.Show.Should().BeFalse();
    }

    [Fact]
    public void SharesOfOneTotal_KeepEverySliceWhenTheLegendIsClicked()
    {
        // Act
        var pie = CreateCircularChartOptions<ChartPoint>([UserColorsPalette.Primary, UserColorsPalette.Secondary]);
        var radar = CreateRadarChartOptions<ChartPoint>([UserColorsPalette.Primary]);

        // Assert
        pie.Legend.OnItemClick.Should().BeOfType<LegendOnItemClick>().Which.ToggleDataSeries.Should().BeFalse();
        pie.Legend.Position.Should().Be(CircularLegendPosition);
        radar.Legend.OnItemClick.Should().BeNull();
        radar.Legend.Position.Should().Be(CircularLegendPosition);
    }
}
