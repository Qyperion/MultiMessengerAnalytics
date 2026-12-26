using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class CallMapChartTests
{
    [Fact]
    public void WritesAScatterSeriesPerKind_OnAUtcDayAxisAndAnHourAxisFromTheDayStart()
    {
        // Arrange
        CallRecord[] calls =
        [
            new("1", new DateTime(2024, 3, 15, 21, 0, 0), "a", CallType.AudioCall, CallOutcome.Completed, 3_600),
            new("2", new DateTime(2024, 3, 16, 2, 30, 0), "b", CallType.AudioCall, CallOutcome.Completed, 60),
            new("3", new DateTime(2024, 4, 1, 9, 0, 0), "b", CallType.VideoCall, CallOutcome.Missed, 0),
        ];
        var map = CallMap.Of(calls, new DayBoundary(4), id => id, secondCallerId: "b");

        // Act
        var json = Write(CallMapChartComponent.Build(map));

        // Assert
        json.GetProperty("useUTC").GetBoolean().Should().BeTrue();
        json.GetProperty("xAxis").GetProperty("type").GetString().Should().Be("time");
        var hours = json.GetProperty("yAxis");
        hours.GetProperty("min").GetDouble().Should().Be(4);
        hours.GetProperty("max").GetDouble().Should().Be(28);
        hours.GetProperty("inverse").GetBoolean().Should().BeTrue();
        var series = json.GetProperty("series");
        series.EnumerateArray().Select(item => item.GetProperty("type").GetString()).Should().Equal("scatter", "scatter");
        series.EnumerateArray().Select(item => item.GetProperty("name").GetString()).Should().Equal("Audio call", "Missed");
        series[0].GetProperty("data").GetArrayLength().Should().Be(2);
        var afterMidnight = series[0].GetProperty("data")[1];
        afterMidnight.GetProperty("value")[0].GetDouble().Should().Be(new DateTimeOffset(2024, 3, 15, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds());
        afterMidnight.GetProperty("value")[1].GetDouble().Should().Be(26.5);
        afterMidnight.GetProperty("symbol").GetString().Should().Be("diamond");
        series[0].GetProperty("data")[0].GetProperty("symbol").GetString().Should().Be("circle");
        series[0].GetProperty("data")[0].GetProperty("symbolSize").GetDouble()
            .Should().BeGreaterThan(afterMidnight.GetProperty("symbolSize").GetDouble());
        series[1].GetProperty("data")[0].GetProperty("symbolSize").GetDouble().Should().Be(CallMapChartComponent.MarkSizePx(0));
    }

    [Theory]
    [InlineData(6.06249, 6.062)]
    [InlineData(6.0625, 6.062)]
    [InlineData(6.06251, 6.063)]
    [InlineData(6.1875, 6.188)]
    public void RoundsHourCoordinateMidpointsToEven(double hourOfDay, double expected)
    {
        var point = new CallMapPoint("1", new DateTime(2024, 3, 15), hourOfDay, CallMapKind.Audio,
            BySecondCaller: false, DurationSeconds: 60, TooltipLines: []);
        var map = new CallMap([point], DayStartHour: 4);

        var json = Write(CallMapChartComponent.Build(map));

        json.GetProperty("series")[0].GetProperty("data")[0].GetProperty("value")[1].GetDouble().Should().Be(expected);
    }

    [Fact]
    public void WithoutCalls_WritesNoSeries()
    {
        // Act
        var json = Write(CallMapChartComponent.Build(CallMap.Empty));

        // Assert
        json.GetProperty("series").GetArrayLength().Should().Be(0);
    }
}
