using AwesomeAssertions;

using BlazorECharts.Options;
using BlazorECharts.Values;
using BlazorECharts.Values.Signatures;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global.Tabs;

public class ChatTreemapTests
{
    [Fact]
    public void WritesAFlatTilePerChat_WithNoDrillDown()
    {
        // Arrange
        var tiles = ChatTiles.Of([("1", "Busy", 300), ("2", "Quiet", 100)], "#13c2c2");

        // Act
        var series = Write(ChatTreemapComponent.Build(tiles)).GetProperty("series");

        // Assert
        series.GetProperty("type").GetString().Should().Be("treemap");
        series.GetProperty("nodeClick").GetBoolean().Should().BeFalse();
        series.GetProperty("roam").GetBoolean().Should().BeFalse();
        series.GetProperty("breadcrumb").GetProperty("show").GetBoolean().Should().BeFalse();
        var busy = series.GetProperty("data")[0];
        busy.GetProperty("name").GetString().Should().Be("Busy");
        busy.GetProperty("value").EnumerateArray().Select(value => value.GetDouble()).Should().Equal(300, 75);
        busy.GetProperty("itemStyle").GetProperty("color").GetString().Should().Be("#13c2c2");
        series.GetProperty("data")[1].TryGetProperty("children", out _).Should().BeFalse();
    }

    [Fact]
    public void LeavesEachLabelToTheSizeOfItsTile()
    {
        // Arrange
        var tiles = ChatTiles.Of([("1", "Busy", 9_800), ("2", "Small", 180), ("3", "Tiny", 20)], "#13c2c2");

        // Act
        var options = ChatTreemapComponent.Build(tiles);
        var data = Write(options).GetProperty("series").GetProperty("data");

        // Assert
        data.EnumerateArray().Select(node => node.TryGetProperty("label", out _)).Should().AllBeEquivalentTo(false, "the series label applies to every tile");
        var layout = options.Series!.Value.Items.Should().ContainSingle().Which.Should().BeOfType<TreemapSeriesOption>().Subject.LabelLayout;
        layout.Should().NotBeNull();
        layout!.Value.TryGet(out JsFunction<LabelLayoutAlternativeSignature>? callback).Should().BeTrue();
        callback.Should().Be(ChartCallbacks.ChatTileLabelLayout);
        Write(options).GetProperty("series").GetProperty("label").GetProperty("ellipsis").GetString().Should().Be("…");
    }
}
