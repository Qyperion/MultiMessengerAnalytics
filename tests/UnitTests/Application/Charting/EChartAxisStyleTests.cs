using AwesomeAssertions;

using BlazorECharts.Options;
using BlazorECharts.Values;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text.Json;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class EChartAxisStyleTests
{
    [Fact]
    public void Line_IsTheNeutralAxisLine_AndANewObjectEachTime()
    {
        // Act
        var axis = WriteAxis(new YAxisValueOption { AxisLine = EChartAxisStyle.Line() });

        // Assert
        axis.GetProperty("axisLine").GetProperty("lineStyle").GetProperty("color").GetString().Should().Be(ChartNeutrals.AxisLine);
        EChartAxisStyle.Line().Should().NotBeSameAs(EChartAxisStyle.Line());
    }

    [Fact]
    public void SplitLine_LeavesShowToECharts()
    {
        // Act
        var splitLine = WriteAxis(new YAxisValueOption { SplitLine = EChartAxisStyle.SplitLine() }).GetProperty("splitLine");

        // Assert
        splitLine.TryGetProperty("show", out _).Should().BeFalse();
        splitLine.GetProperty("lineStyle").GetProperty("color").GetString().Should().Be(ChartNeutrals.SplitLine);
    }

    [Fact]
    public void ShownSplitLine_DrawsTheLines_InTheGivenColor()
    {
        // Act
        var splitLine = WriteAxis(new XAxisCategoryOption { SplitLine = EChartAxisStyle.ShownSplitLine(ChartNeutrals.FaintSplitLine) })
            .GetProperty("splitLine");

        // Assert
        splitLine.GetProperty("show").GetBoolean().Should().BeTrue();
        splitLine.GetProperty("lineStyle").GetProperty("color").GetString().Should().Be(ChartNeutrals.FaintSplitLine);
    }

    private static JsonElement WriteAxis(YAxisOption axis) =>
        EChartJson.Write(new ChartOptions { YAxis = axis }).GetProperty("yAxis");

    private static JsonElement WriteAxis(XAxisOption axis) =>
        EChartJson.Write(new ChartOptions { XAxis = axis }).GetProperty("xAxis");
}
