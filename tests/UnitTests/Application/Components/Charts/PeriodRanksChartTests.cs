using AwesomeAssertions;

using BlazorECharts.Events;
using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;

using System.Globalization;
using System.Text.Json;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class PeriodRanksChartTests
{
    [Fact]
    public void WritesALinePerMember_WithTheFirstPlaceOnTop_AndABandOverAQuietRun()
    {
        // Arrange
        var ranks = new PeriodRanks(
            ["Jan 2024", "Feb 2024", "Mar 2024"],
            [
                new PeriodRankLine("Ann", "#ff0000", [new PeriodRankPlace(1, 60), null, new PeriodRankPlace(2, 20)]),
                new PeriodRankLine("Bob", "#00ff00", [new PeriodRankPlace(2, 40), null, new PeriodRankPlace(1, 70)]),
            ],
            [(1, 1)]);

        // Act
        var json = Write(new RanksProbe(ranks).Options);

        // Assert
        var series = json.GetProperty("series");
        series.EnumerateArray().Select(line => line.GetProperty("name").GetString()).Should().Equal("Ann", "Bob");
        series[0].GetProperty("data")[2].EnumerateArray().Select(item => item.ToString()).Should().Equal("Mar 2024", "2", "20");
        series[0].GetProperty("data")[1].EnumerateArray().Select(item => (item.ValueKind, item.ToString())).Should().Equal(
            (JsonValueKind.String, "Feb 2024"), (JsonValueKind.Null, string.Empty), (JsonValueKind.Null, string.Empty));
        series[0].GetProperty("endLabel").GetProperty("show").GetBoolean().Should().BeTrue();
        series[0].GetProperty("labelLayout").GetProperty("moveOverlap").GetString().Should().Be("shiftY");
        var band = series[0].GetProperty("markArea").GetProperty("data")[0];
        band[0].GetProperty("xAxis").GetString().Should().Be("Jan 2024");
        band[1].GetProperty("xAxis").GetString().Should().Be("Mar 2024");
        (series[1].TryGetProperty("markArea", out var secondBand) && secondBand.ValueKind != JsonValueKind.Null).Should().BeFalse();
        json.GetProperty("yAxis").GetProperty("inverse").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public void EndsThePlacesAtTheWorstOneTakenInTheShownPeriods_NotAtTheCountOfLines()
    {
        // Arrange
        var ranks = new PeriodRanks(
            ["2024", "2025"],
            [.. Enumerable.Range(1, 10).Select(place => new PeriodRankLine(
                $"Chat {place}", "#ff0000", place <= 5 ? [new PeriodRankPlace(place, 100 - place), null] : [null, null]))],
            []);
        var expected = Write(new ChartOptions { YAxis = new YAxisValueOption { Max = ChartCallbacks.WorstShownPlace } })
            .GetProperty("yAxis").GetProperty("max").GetRawText();

        // Act
        var json = Write(new RanksProbe(ranks).Options);

        // Assert
        json.GetProperty("yAxis").GetProperty("max").GetRawText().Should().Be(expected);
        json.GetProperty("yAxis").GetProperty("min").GetInt32().Should().Be(1);
    }

    [Fact]
    public void ForChats_WritesALinePerStackedChat_InItsStackedColor_ByYear()
    {
        // Arrange
        OverTimeSeries Series(string name, params long[] messages) =>
            new(name, [.. messages.Select((count, index) => new OverTimePoint((2022 + index).ToString(CultureInfo.InvariantCulture), count, 0))]);
        var stacked = new[]
        {
            Series("Ann", 900, 100),
            Series("Bob", 300, 700),
            Series("Others (4)", 5000, 5000) with { IsOthers = true },
        };

        // Act
        var json = Write(new RanksProbe(GlobalOverTimeView.RanksByChat(stacked, ["#ff0000", "#00ff00", "#999999"], minMessages: 50)).Options);

        // Assert
        var series = json.GetProperty("series");
        series.EnumerateArray().Select(line => line.GetProperty("name").GetString()).Should().Equal("Ann", "Bob");
        series.EnumerateArray().Select(line => line.GetProperty("lineStyle").GetProperty("color").GetString()).Should().Equal("#ff0000", "#00ff00");
        series[1].GetProperty("data")[1].EnumerateArray().Select(item => item.ToString()).Should().Equal("2023", "1", "700");
        json.GetProperty("xAxis").GetProperty("data").EnumerateArray().Select(year => year.GetString()).Should().Equal("2022", "2023");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void PastTheWindow_OpensOnTheLastPeriods_WithASliderAndALegend(int periodsPastWindow, bool windowed)
    {
        // Arrange
        int window = StatisticsDisplayConstants.Trends.RankedPeriodsWindow;
        var periods = Enumerable.Range(1, window + periodsPastWindow).Select(index => $"P{index}").ToList();
        var ranks = new PeriodRanks(
            periods,
            [
                new PeriodRankLine("Ann", "#ff0000", [.. periods.Select(_ => (PeriodRankPlace?)new PeriodRankPlace(1, 60))]),
                new PeriodRankLine("Bob", "#00ff00", [.. periods.Select(_ => (PeriodRankPlace?)new PeriodRankPlace(2, 40))]),
            ],
            []);

        // Act
        var json = Write(new RanksProbe(ranks).Options);

        // Assert
        bool hasZoom = json.TryGetProperty("dataZoom", out var zoom) && zoom.ValueKind != JsonValueKind.Null;
        bool hasLegend = json.TryGetProperty("legend", out var legend) && legend.ValueKind != JsonValueKind.Null;
        hasZoom.Should().Be(windowed);
        hasLegend.Should().Be(windowed);
        if (!windowed)
            return;

        zoom.EnumerateArray().Select(item => item.GetProperty("type").GetString()).Should().Equal("slider", "inside");
        foreach (var item in zoom.EnumerateArray())
        {
            item.GetProperty("startValue").GetString().Should().Be(periods[^window]);
            item.GetProperty("endValue").GetString().Should().Be(periods[^1]);
            item.GetProperty("maxValueSpan").GetInt32().Should().Be(window - 1);
        }
        zoom[1].GetProperty("zoomOnMouseWheel").GetString().Should().Be("ctrl");
        legend.GetProperty("data").EnumerateArray().Select(name => name.GetString()).Should().Equal("Ann", "Bob");
    }

    [Fact]
    public void OpensWithoutTheNameOfALine_ThatHasNoPlaceInTheLastPeriods()
    {
        // Arrange
        var ranks = OneLeavesOneJoins(leftLast: 20);

        // Act
        var json = Write(new RanksProbe(ranks).Options);

        // Assert
        NamesShown(json).Should().Equal(("Left", false), ("Always", true), ("Joined", true));
        json.GetProperty("legend").GetProperty("data").GetArrayLength().Should().Be(3, "the legend keeps the name the line's end lost");
    }

    [Theory]
    [InlineData(0, 100, true, true, true)]
    [InlineData(0, 40, true, true, false)]
    [InlineData(60, 100, false, true, true)]
    [InlineData(49.7, 100, true, true, true)]
    [InlineData(50.6, 100, false, true, true)]
    public void MovingTheWindow_NamesOnlyTheLinesWithAPlaceInIt(double startPercent, double endPercent, bool left, bool always, bool joined)
    {
        // Arrange — "Left" has its last place at index 50 of 0…100, "Joined" its first at 60.
        var ranks = OneLeavesOneJoins();
        var zoom = JsonSerializer.SerializeToElement(new { type = "datazoom", start = startPercent, end = endPercent });

        // Act
        var shown = PeriodRanksChartComponent.ShownPeriods(new DataZoomEvent(zoom), ranks.Periods.Count);

        // Assert
        shown.Should().NotBeNull();
        PeriodRanksChartComponent.NamedLines(ranks, shown!.Value.First, shown.Value.Last).Should().Equal(left, always, joined);
    }

    [Fact]
    public void NamesMergedIn_TouchNothingElseOfALine()
    {
        // Act
        var json = Write(PeriodRanksChartComponent.NamesOf(OneLeavesOneJoins(), [true, true, false]));

        // Assert
        NamesShown(json).Should().Equal(("Left", true), ("Always", true), ("Joined", false));
        json.EnumerateObject().Select(property => property.Name).Should().Equal("series");
        json.GetProperty("series")[0].EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo("type", "name", "endLabel");
    }

    private static PeriodRanks OneLeavesOneJoins(int leftLast = 50)
    {
        const int periods = 101;
        PeriodRankLine Line(string name, int first, int last) => new(
            name, "#ff0000", [.. Enumerable.Range(0, periods).Select(period => period >= first && period <= last ? new PeriodRankPlace(1, 60) : null)]);
        return new PeriodRanks(
            [.. Enumerable.Range(0, periods).Select(period => $"P{period}")],
            [Line("Left", 0, leftLast), Line("Always", 0, periods - 1), Line("Joined", 60, periods - 1)],
            []);
    }

    private static IEnumerable<(string?, bool)> NamesShown(JsonElement json) => json.GetProperty("series").EnumerateArray()
        .Select(line => (line.GetProperty("name").GetString(), line.GetProperty("endLabel").GetProperty("show").GetBoolean()));

    [Fact]
    public void WithoutPlaces_HasNoOptions()
    {
        // Act
        var probe = new RanksProbe(PeriodRanks.Empty);

        // Assert
        probe.Options.Should().BeNull();
    }

    private sealed class RanksProbe : PeriodRanksChartComponent
    {
        public RanksProbe(PeriodRanks ranks)
        {
            Ranks = ranks;
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;
    }
}
