using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;

using System.Text.Json;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class WordFlowChartTests
{
    [Fact]
    public void WritesALinePerWord_WithAPlaqueOnEachOfItsYears()
    {
        // Arrange
        var flow = new WordFlow(
            [2022, 2023],
            [
                new WordFlowPath("завтра", [new WordFlowPlace(1, 10), new WordFlowPlace(2, 8)], "#1890ff"),
                new WordFlowPath("яблоко", [new WordFlowPlace(2, 5), null], null),
            ],
            Depth: 2);

        // Act
        var json = Write(new WordFlowProbe(flow).Options);

        // Assert
        var series = json.GetProperty("series");
        series.GetArrayLength().Should().Be(2);
        series[0].GetProperty("name").GetString().Should().Be("завтра");
        series[0].GetProperty("symbol").GetString().Should().Be("roundRect");
        series[0].GetProperty("data")[1].EnumerateArray().Select(item => item.ToString()).Should().Equal("2023", "2", "8");
        series[1].GetProperty("data")[1].ValueKind.Should().Be(JsonValueKind.Null);
        series[0].GetProperty("emphasis").GetProperty("focus").GetString().Should().Be("series");
        json.GetProperty("yAxis").GetProperty("inverse").GetBoolean().Should().BeTrue();
    }

    private sealed class WordFlowProbe : WordFlowChartComponent
    {
        public WordFlowProbe(WordFlow flow)
        {
            Flow = flow;
            EmptyText = "";
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;
    }
}
