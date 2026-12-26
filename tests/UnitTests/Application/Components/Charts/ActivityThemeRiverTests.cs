using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class ActivityThemeRiverTests
{
    [Fact]
    public void WritesABandPerAuthor()
    {
        // Act
        var json = Write(OfMonths(1, "u1", "u2", "u3").BuiltOptions);

        // Assert
        json.GetProperty("series").GetArrayLength().Should().Be(3);
        json.GetProperty("xAxis").GetProperty("type").GetString().Should().Be("time");
    }

    [Fact]
    public void StepsTheCountsByWholeMessages() =>
        Write(OfMonths(1).BuiltOptions).GetProperty("yAxis").GetProperty("minInterval").GetDouble().Should().Be(1);

    // Unbounded, the axis of a few months steps by days and names one month at every step.
    [Fact]
    public void StepsTheAxisByWholeMonths_HoweverShortTheHistoryOrFarTheZoom()
    {
        // Act
        var json = Write(OfMonths(3).BuiltOptions);

        // Assert
        json.GetProperty("xAxis").GetProperty("minInterval").GetDouble().Should().Be(TimeSpan.FromDays(28).TotalMilliseconds);
        json.GetProperty("dataZoom").EnumerateArray().Select(zoom => zoom.GetProperty("minValueSpan").GetDouble())
            .Should().OnlyContain(span => span == EChartAxisStyle.NarrowestTimeZoomMs);
    }

    [Fact]
    public void LongHistory_StopsItsSliderAtTheSameNarrowestZoom()
    {
        // Act
        var zooms = Write(OfMonths(25).BuiltOptions).GetProperty("dataZoom");

        // Assert
        zooms.GetArrayLength().Should().Be(2);
        zooms.EnumerateArray().Select(zoom => zoom.GetProperty("minValueSpan").GetDouble())
            .Should().OnlyContain(span => span == EChartAxisStyle.NarrowestTimeZoomMs);
    }

    [Fact]
    public void PutsAMonthOnItsFirstDay_InTheAxisOwnClock()
    {
        // Act
        var json = Write(OfMonths(1).BuiltOptions);

        // Assert
        json.GetProperty("useUTC").GetBoolean().Should().BeTrue();
        json.GetProperty("series")[0].GetProperty("data")[0][0].GetDouble().Should().Be(ChartTime.AxisMs(new DateTime(2024, 1, 1)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void DrawsADot_OnlyForALoneMonth_WhichHasNoLine(int months, bool shown)
    {
        // Act
        var series = Write(OfMonths(months).BuiltOptions).GetProperty("series");

        // Assert
        series.EnumerateArray().Select(band => band.GetProperty("showSymbol").GetBoolean()).Should().OnlyContain(shows => shows == shown);
    }

    private static RiverProbe OfMonths(int count, params string[] ids)
    {
        var counts = Enumerable.Range(0, count).ToDictionary(index => new DateOnly(2024, 1, 1).AddMonths(index), index => 10 + index);
        return new RiverProbe([.. (ids is [] ? ["u1", "u2"] : ids).Select(id => new ThemeRiverSeries(id, counts))]);
    }

    [Theory]
    [InlineData(false, 10, "total")]
    [InlineData(true, -10, null)]
    public void TheSecondOfTwoBands_StacksOnTheFirst_UnlessTheyAreMirrored(bool mirrored, double second, string? stack)
    {
        // Act
        var series = Write(new RiverProbe(OfMonths(1).Series, mirrored).BuiltOptions).GetProperty("series");

        // Assert
        series[0].GetProperty("data")[0][1].GetDouble().Should().Be(10);
        series[1].GetProperty("data")[0][1].GetDouble().Should().Be(second);
        series[1].GetProperty("stack").GetString().Should().Be(stack);
    }

    [Fact]
    public void GivenSeries_KeepTheirOrder_SoTheFoldOfTheRestStaysLastHoweverBusy()
    {
        // Arrange
        var month = new DateOnly(2024, 1, 1);
        IReadOnlyList<ThemeRiverSeries> series =
        [
            new("u1", new Dictionary<DateOnly, int> { [month] = 30 }),
            new("u2", new Dictionary<DateOnly, int> { [month] = 20 }),
            new("u3", new Dictionary<DateOnly, int> { [month] = 900 }),
        ];

        // Act
        var river = new RiverProbe(series);

        // Assert
        river.LegendNames.Should().Equal("User1", "User2", "User3");
    }

    [Fact]
    public void Legend_ScrollsInOneRow_SoManyMembersNeverWrapUnderTheZoomSlider()
    {
        // Act
        var river = OfMonths(1);

        // Assert
        river.LegendScrolls.Should().BeTrue();
    }

    [Fact]
    public void Rebuilds_OnANewColorMap_ButNotOnTheSameParametersAgain()
    {
        // Arrange
        var river = OfMonths(1);
        var built = river.BuiltOptions;

        // Act
        river.PassAgain();
        var afterRepeat = river.BuiltOptions;
        river.Recolor("#ff0000");

        // Assert
        afterRepeat.Should().BeSameAs(built);
        river.BuiltOptions.Should().NotBeSameAs(built);
    }

    private sealed class RiverProbe : ActivityThemeRiverComponent
    {
        public RiverProbe(IReadOnlyList<ThemeRiverSeries> series, bool mirrored = false)
        {
            Series = series;
            Mirrored = mirrored;
            UserNames = ThreeMemberChat.Names;
            UserColors = ThreeMemberChat.Colors;
            OnParametersSet();
        }

        public ChartOptions? BuiltOptions => Options;

        public void PassAgain() => OnParametersSet();

        public void Recolor(string color)
        {
            UserColors = UserColors.ToDictionary(entry => entry.Key, _ => color);
            OnParametersSet();
        }

        public bool LegendScrolls =>
            Options?.Legend?.Items.Single() is { } legend && legend.TryGet(out ScrollableLegendOption? _);

        public IReadOnlyList<string> LegendNames =>
            Options?.Legend?.Items.Single() is { } legend && legend.TryGet(out ScrollableLegendOption? scrollable)
                ? [.. (scrollable.Data ?? []).Select(item => item is { } name && name.TryGet(out string? text) ? text : "")]
                : [];
    }
}
