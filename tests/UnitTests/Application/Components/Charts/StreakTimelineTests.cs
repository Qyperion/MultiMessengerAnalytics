using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class StreakTimelineTests
{
    [Fact]
    public void WritesMonthBarsOnAUtcTimeAxis_AndABandPerStreakAndSilence()
    {
        // Act
        var json = Write(new StreakTimelineProbe().Options);

        // Assert
        var series = json.GetProperty("series");
        series.EnumerateArray().Select(item => item.GetProperty("type").GetString()).Should().Equal("bar", "line", "line");
        series[0].GetProperty("data").GetArrayLength().Should().Be(3);
        series[1].GetProperty("markArea").GetProperty("data").GetArrayLength().Should().Be(1);
        series[2].GetProperty("markArea").GetProperty("data").GetArrayLength().Should().Be(2);
        series[2].GetProperty("markArea").GetProperty("data")[0][0].GetProperty("name").GetString().Should().Be("20 d");
        json.GetProperty("xAxis").GetProperty("type").GetString().Should().Be("time");
        json.GetProperty("xAxis").GetProperty("axisLabel").GetProperty("rich").GetProperty("primary").GetProperty("fontWeight").GetString().Should().Be("normal");
        json.GetProperty("useUTC").GetBoolean().Should().BeTrue();
        json.GetProperty("dataZoom").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public void NamesTheValueAxisAlongIt_LeavingTheRowsAboveThePlotToTheBandLabels()
    {
        // Act
        var yAxis = Write(new StreakTimelineProbe().Options).GetProperty("yAxis");

        // Assert
        yAxis.GetProperty("name").GetString().Should().Be("Messages per month");
        yAxis.GetProperty("nameLocation").GetString().Should().Be("middle");
        yAxis.GetProperty("nameRotate").GetDouble().Should().Be(90);
        yAxis.GetProperty("nameGap").GetDouble().Should().BeGreaterThan(0);
    }

    [Fact]
    public void StepsTheCountsByWholeMessages() =>
        Write(new StreakTimelineProbe().Options).GetProperty("yAxis").GetProperty("minInterval").GetDouble().Should().Be(1);

    [Fact]
    public void LabelsStreaksAboveThePlot_TwoRowsOverTheSilences_WhereNoMonthBarCoversThem()
    {
        // Act
        var json = Write(new StreakTimelineProbe().Options);

        // Assert
        var silences = json.GetProperty("series")[1].GetProperty("markArea");
        var streaks = json.GetProperty("series")[2].GetProperty("markArea");
        streaks.TryGetProperty("label", out _).Should().BeFalse("a streak's label takes the default place above its band, as a silence's");
        silences.TryGetProperty("label", out _).Should().BeFalse();
        Offset(silences.GetProperty("data")[0][0]).Should().Equal(0, 0);
        Offset(streaks.GetProperty("data")[0][0]).Should().Equal(0, -26);
        json.GetProperty("grid").GetProperty("top").GetDouble().Should().Be(83, "the legend and four rows of labels stand above the plot");

        static IEnumerable<double> Offset(System.Text.Json.JsonElement start) =>
            start.GetProperty("label").GetProperty("offset").EnumerateArray().Select(item => item.GetDouble());
    }

    private sealed class StreakTimelineProbe : StreakTimelineComponent
    {
        public StreakTimelineProbe()
        {
            Model = new StreakTimelineModel(
                [.. Enumerable.Range(1, 3).Select(month => new ActivityPoint(new DateTime(2024, month, 1), month * 10))],
                Streaks: [Days(new DateTime(2024, 1, 5), 20), Days(new DateTime(2024, 3, 1), 4)],
                Silences: [Days(new DateTime(2024, 2, 1), 12)]);
            EmptyText = "";
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;

        private static TimePeriod Days(DateTime first, int count) => new(first, first.AddDays(count - 1));
    }
}
