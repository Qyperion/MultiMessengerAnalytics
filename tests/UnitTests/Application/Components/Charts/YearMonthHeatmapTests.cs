using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class YearMonthHeatmapTests
{
    [Fact]
    public void WritesTheCellsInTheirOwnColors_AndABarOfTotalsOnEachSide()
    {
        // Arrange
        var activity = new YearMonthActivity(
        [
            new YearMonthRow(2022, "#1890ff", [null, null, null, null, 4, 0, 10, 0, 0, 0, 0, 6], "from 25 May"),
            new YearMonthRow(2023, "#52c41a", [20, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0], PartialNote: null),
        ]);

        // Act
        var json = Write(YearMonthHeatmapComponent.Build(activity));

        // Assert
        var series = json.GetProperty("series");
        series.EnumerateArray().Select(item => item.GetProperty("type").GetString()).Should().Equal("heatmap", "bar", "bar");
        var cells = series[0].GetProperty("data");
        cells.GetArrayLength().Should().Be(8 + 12, "a month outside the history is left blank");
        cells[0].GetProperty("value").EnumerateArray().Select(part => part.ToString()).Should().Equal("May", "2022", "4");
        cells[0].GetProperty("itemStyle").GetProperty("color").GetString().Should().Be(activity.CellColor(activity.Years[0], 4));
        cells[8].GetProperty("itemStyle").GetProperty("color").GetString().Should().Be("#52c41a");
        series[1].GetProperty("data").GetArrayLength().Should().Be(12);
        series[1].GetProperty("data")[0].GetProperty("value").GetInt32().Should().Be(20);
        var years = series[2].GetProperty("data");
        years.GetArrayLength().Should().Be(2);
        years[0].GetProperty("itemStyle").TryGetProperty("decal", out _).Should().BeTrue("a partial year is hatched");
        TooltipLines(years[0]).First().Should().Be("2022 (from 25 May)");
        years[1].GetProperty("itemStyle").GetProperty("color").GetString().Should().Be("#52c41a");
        years[1].GetProperty("itemStyle").TryGetProperty("decal", out _).Should().BeFalse();
        json.GetProperty("grid").GetArrayLength().Should().Be(3);
        json.TryGetProperty("visualMap", out _).Should().BeFalse("each cell carries its own color");
        json.GetProperty("yAxis")[0].GetProperty("data").EnumerateArray().Select(year => year.GetString()).Should().Equal("2022", "2023");
    }
}
