using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class WeekdayHourHeatmapTests
{
    [Fact]
    public void WritesTheCellsAndAStackOfTotalsOnEachSide()
    {
        // Act
        var json = Write(new WeekdayHourProbe().Options);

        // Assert — the cells, then per side a bar for each of two members, one for the rest and one for the totals.
        var series = json.GetProperty("series");
        series.EnumerateArray().Select(item => item.GetProperty("type").GetString())
            .Should().Equal(["heatmap", .. Enumerable.Repeat("bar", 8)]);
        series[0].GetProperty("data").GetArrayLength().Should().Be(7 * 24);
        series[1].GetProperty("data").GetArrayLength().Should().Be(24);
        series[5].GetProperty("data").GetArrayLength().Should().Be(7);
        series[3].GetProperty("name").GetString().Should().Be("Others");
        json.GetProperty("grid").GetArrayLength().Should().Be(3);
        json.GetProperty("visualMap").GetProperty("seriesIndex").GetInt32().Should().Be(0);
    }

    private sealed class WeekdayHourProbe : WeekdayHourHeatmapComponent
    {
        public WeekdayHourProbe()
        {
            var stats = Analyses.PrivateChat("d", "d", ThreeMemberChat.Messages, ThreeMemberChat.Users);
            Activity = WeekdayHourActivity.Of(
                stats.WholeDialogStatistics.DateStatistics,
                [.. stats.UsersStatistics.Where(user => user.User is not null).Take(2).Select(user => (user.MemberId, "#1890ff", user.DateStatistics))],
                restName: "Others",
                restColor: "#bfbfbf");
            EmptyText = "";
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;
    }
}
