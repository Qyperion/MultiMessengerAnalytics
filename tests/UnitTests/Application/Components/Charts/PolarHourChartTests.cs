using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class PolarHourChartTests
{
    [Fact]
    public void OfTwoPeople_WritesTheirBarsOnOneCircle_AndTheRingLabelsOnASecond()
    {
        // Act
        var json = Write(new PolarHourProbe(new HourClock([Hours("Ann"), Hours("Bob")], Lines: [])).Options);

        // Assert
        var series = json.GetProperty("series");
        series.EnumerateArray().Select(item => item.GetProperty("type").GetString()).Should().Equal("bar", "bar");
        series.EnumerateArray().Select(item => item.GetProperty("coordinateSystem").GetString()).Should().Equal("polar", "polar");
        series[0].GetProperty("data").GetArrayLength().Should().Be(HourClock.Hours);
        json.GetProperty("polar").GetArrayLength().Should().Be(2);
        json.GetProperty("angleAxis")[0].GetProperty("data").GetArrayLength().Should().Be(HourClock.Hours);
        json.GetProperty("radiusAxis")[1].GetProperty("max").GetDouble()
            .Should().Be(json.GetProperty("radiusAxis")[0].GetProperty("max").GetDouble());
        json.GetProperty("legend").GetProperty("data").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public void OfAGroup_ClosesEachMemberLine_OnAValueAxisOverTheBars()
    {
        // Act
        var json = Write(new PolarHourProbe(new HourClock([Hours("All")], [Hours("Ann"), Hours("Bob", emphasized: true)])).Options);

        // Assert
        var series = json.GetProperty("series");
        series.EnumerateArray().Select(item => item.GetProperty("type").GetString()).Should().Equal("bar", "line", "line");
        var loop = series[1].GetProperty("data");
        loop.GetArrayLength().Should().Be(HourClock.Hours + 1);
        loop[HourClock.Hours][0].GetDouble().Should().Be(loop[0][0].GetDouble(), "the loop ends where it began");
        loop[HourClock.Hours][1].GetInt32().Should().Be(HourClock.Hours);
        series[1].GetProperty("polarIndex").GetInt32().Should().Be(1);
        series[2].GetProperty("lineStyle").GetProperty("width").GetDouble()
            .Should().BeGreaterThan(series[1].GetProperty("lineStyle").GetProperty("width").GetDouble());
        json.GetProperty("polar").GetArrayLength().Should().Be(3);
        json.GetProperty("angleAxis")[1].GetProperty("max").GetInt32().Should().Be(HourClock.Hours);
    }

    [Fact]
    public void OfOneMember_NeedsNoLegend_AndDrawsNothingWithoutMessages()
    {
        // Act
        var json = Write(new PolarHourProbe(new HourClock([Hours("Ann")], Lines: [])).Options);
        var silent = new PolarHourProbe(new HourClock([new HourClockSeries("Ann", "#1890ff", new double[HourClock.Hours])], Lines: []));

        // Assert
        json.TryGetProperty("legend", out _).Should().BeFalse();
        silent.Options.Should().BeNull();
    }

    [Fact]
    public void WithItsMessages_EachHourTellsThemInTheTooltip_BarsAndLinesAlike()
    {
        // Arrange
        int[] messages = [.. Enumerable.Range(0, HourClock.Hours).Select(hour => hour == 0 ? 1 : hour)];
        var counted = Hours("All") with { Messages = messages };

        // Act
        var json = Write(new PolarHourProbe(new HourClock([counted], [Hours("Ann") with { Messages = messages }])).Options);

        // Assert
        var series = json.GetProperty("series");
        series[0].GetProperty("data")[0].GetProperty("tooltipLines")[0].GetString().Should().Be("1 message");
        series[0].GetProperty("data")[5].GetProperty("value").GetDouble().Should().Be(0);
        series[1].GetProperty("data")[5].GetProperty("tooltipLines")[0].GetString().Should().Be("5 messages");
        series[1].GetProperty("data")[HourClock.Hours].GetProperty("tooltipLines")[0].GetString().Should().Be("1 message", "the loop's last point is hour 00 again");
    }

    private static HourClockSeries Hours(string name, bool emphasized = false) =>
        new(name, "#1890ff", [.. Enumerable.Range(0, HourClock.Hours).Select(hour => hour < 8 ? 0 : 6.25)], emphasized);

    private sealed class PolarHourProbe : PolarHourChartComponent
    {
        public PolarHourProbe(HourClock clock)
        {
            Clock = clock;
            EmptyText = "";
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;
    }
}
