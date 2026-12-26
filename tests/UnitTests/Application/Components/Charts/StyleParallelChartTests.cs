using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class StyleParallelChartTests
{
    [Fact]
    public void WritesAnAxisPerDimensionAndALinePerMember()
    {
        // Arrange
        var parallels = new StyleParallels(
            [new(StyleDimension.MeanMessageLength, "Average message length"), new(StyleDimension.Commas, "Commas %")],
            [
                new("Ann", "#ff0000", [40.5, 12], ["Average message length: 40,50 chars", "Commas %: 12%"]),
                new("Bob", "#00ff00", [18, 3], ["Average message length: 18,00 chars", "Commas %: 3%"]),
                new("Cy", "#0000ff", [25, 0], ["Average message length: 25,00 chars", "Commas %: 0%"]),
            ]);

        // Act
        var json = Write(new ParallelProbe(parallels).Options);

        // Assert
        json.GetProperty("parallelAxis").EnumerateArray().Select(axis => (axis.GetProperty("dim").GetInt32(), axis.GetProperty("name").GetString()))
            .Should().Equal((0, "Average message\nlength"), (1, "Commas %"));
        var series = json.GetProperty("series");
        series.EnumerateArray().Select(line => line.GetProperty("type").GetString()).Should().Equal("parallel", "parallel", "parallel");
        series.EnumerateArray().Select(line => line.GetProperty("lineStyle").GetProperty("color").GetString())
            .Should().Equal("#ff0000", "#00ff00", "#0000ff");
        series[0].GetProperty("data")[0].GetProperty("value").EnumerateArray().Select(value => value.GetDouble()).Should().Equal(40.5, 12);
        TooltipLines(series[0].GetProperty("data")[0]).Should().Equal("Average message length: 40,50 chars", "Commas %: 12%");
    }

    [Fact]
    public void PutsABackdropUnderEveryScaleLabel()
    {
        // Arrange
        var parallels = new StyleParallels(
            [new(StyleDimension.MeanMessageLength, "Average message length"), new(StyleDimension.Commas, "Commas %")],
            [new("Ann", "#ff0000", [40.5, 12], ["Average message length: 40,50 chars", "Commas %: 12%"])]);

        // Act
        var axes = Write(new ParallelProbe(parallels).Options).GetProperty("parallelAxis");

        // Assert
        foreach (var label in axes.EnumerateArray().Select(axis => axis.GetProperty("axisLabel")))
        {
            label.GetProperty("backgroundColor").GetString().Should().Be(ChartNeutrals.LabelBackdrop);
            label.GetProperty("padding").EnumerateArray().Select(value => value.GetDouble()).Should().Equal(1, 3);
        }
    }

    [Fact]
    public void WithoutLines_HasNoOptions()
    {
        // Act
        var probe = new ParallelProbe(new StyleParallels([], []));

        // Assert
        probe.Options.Should().BeNull();
    }

    private sealed class ParallelProbe : StyleParallelChartComponent
    {
        public ParallelProbe(StyleParallels parallels)
        {
            Parallels = parallels;
            EmptyText = "";
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;
    }
}
