using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;

using System.Text.Json;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class AnnualWaterfallChartTests
{
    [Fact]
    public void StacksTheChangesOnATransparentBase_AndHatchesAPartialYear()
    {
        // Arrange
        var waterfall = new AnnualWaterfall(
        [
            new AnnualWaterfallStep(2022, 100, null, IsPartial: true, ["2022 (from 10 January)", "100 messages"]),
            new AnnualWaterfallStep(2023, 150, 100, IsPartial: false, ["2023", "150 messages", "vs 2022: +50 (+50,00%)"]),
            new AnnualWaterfallStep(2024, 120, 150, IsPartial: false, ["2024", "120 messages", "vs 2023: −30 (−20,00%)"]),
        ]);

        // Act
        var json = Write(new WaterfallProbe(waterfall).Options);

        // Assert — the base, the first year, the rises, the falls and the connector.
        var series = json.GetProperty("series");
        series.EnumerateArray().Select(item => item.GetProperty("type").GetString()).Should().Equal("bar", "bar", "bar", "bar", "line");
        series[0].GetProperty("data").EnumerateArray().Select(item => item.GetInt32()).Should().Equal(0, 100, 120);
        series[1].GetProperty("data")[0].GetProperty("itemStyle").GetProperty("decal").GetProperty("rotation").GetDouble().Should().BeGreaterThan(0);
        series[2].GetProperty("data")[1].GetInt32().Should().Be(50);
        series[3].GetProperty("data")[2].GetInt32().Should().Be(30);
        series[3].GetProperty("data")[1].ValueKind.Should().Be(JsonValueKind.Null);
        series[4].GetProperty("step").GetString().Should().Be("middle");
        TooltipLines(series[4].GetProperty("data")[1]).Should().Equal("2023", "150 messages", "vs 2022: +50 (+50,00%)");
        json.GetProperty("yAxis").GetProperty("minInterval").GetDouble().Should().Be(1, "messages are counted whole");
    }

    [Fact]
    public void OfOneYear_DrawsNothing()
    {
        // Arrange
        var waterfall = new AnnualWaterfall([new AnnualWaterfallStep(2022, 100, null, IsPartial: false, ["2022", "100 messages"])]);

        // Act & Assert
        new WaterfallProbe(waterfall).Options.Should().BeNull();
    }

    private sealed class WaterfallProbe : AnnualWaterfallChartComponent
    {
        public WaterfallProbe(AnnualWaterfall waterfall)
        {
            Waterfall = waterfall;
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;
    }
}
