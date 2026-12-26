using AwesomeAssertions;

using BlazorECharts.Options;
using BlazorECharts.Values;
using BlazorECharts.Values.Signatures;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

using System.Text.Json;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class ErasChartTests
{
    [Fact]
    public void ACountedMeasure_StepsItsAxisByWholeNumbers()
    {
        // Act
        var axis = Write(ErasChartComponent.Build(Model(isCount: true))).GetProperty("yAxis");

        // Assert
        axis.GetProperty("minInterval").GetDouble().Should().Be(1);
    }

    [Fact]
    public void AMeasureOfAnotherKind_LeavesItsAxisSteps_ToECharts()
    {
        // Act
        var axis = Write(ErasChartComponent.Build(Model(isCount: false))).GetProperty("yAxis");

        // Assert
        (axis.TryGetProperty("minInterval", out var minInterval) && minInterval.ValueKind != JsonValueKind.Null)
            .Should().BeFalse("a message length of one or two characters is still a length");
    }

    // In whole numbers the half-minute steps of a quick chat read 0, 0, 1, 1, 2.
    [Fact]
    public void AMeasureOfAnotherKind_WritesItsTicksWithTheirDecimals()
    {
        // Act
        var minutes = TickFormatter(Model(isCount: false));
        var messages = TickFormatter(Model(isCount: true));
        var shares = TickFormatter(Model(isCount: false) with { IsPercent = true });

        // Assert
        minutes.Should().Be(ChartCallbacks.DecimalTick);
        messages.Should().Be(ChartCallbacks.AbsoluteNumber);
        shares.Should().Be(ChartCallbacks.PercentTick);
    }

    private static JsFunction? TickFormatter(ErasChartModel model)
    {
        var axis = ErasChartComponent.Build(model).YAxis!.Value.Items.Should().ContainSingle().Subject;
        axis!.Value.TryGet(out YAxisValueOption? values).Should().BeTrue();
        return values!.AxisLabel!.Formatter!.Value.TryGet(out JsFunction<AxisLabelFormatterAlternativeSignature>? callback) ? callback : null;
    }

    [Fact]
    public void ALoneWeek_InTheMiddleOrAtAnEndOfTheLine_GetsADotOfTheLineColor()
    {
        // Act
        var series = Write(ErasChartComponent.Build(Model(5, null, 3, 4, null, 6, null, 2))).GetProperty("series");

        // Assert — the weeks next to a week with a value join the line and get no dot.
        series.GetArrayLength().Should().Be(3);
        var dots = series[2];
        dots.GetProperty("type").GetString().Should().Be("scatter");
        dots.GetProperty("symbol").GetString().Should().Be("circle");
        dots.GetProperty("symbolSize").GetDouble().Should().Be(7);
        dots.GetProperty("itemStyle").GetProperty("color").GetString().Should().Be(UserColorsPalette.Primary);
        dots.GetProperty("itemStyle").GetProperty("borderColor").GetString().Should().Be(ChartNeutrals.Background);
        dots.GetProperty("data").EnumerateArray().Select(point => (point[0].GetDouble(), point[1].GetDouble()))
            .Should().Equal((WeekMs(0), 5), (WeekMs(5), 6), (WeekMs(7), 2));
    }

    [Fact]
    public void TheLoneWeeksDots_StayOutOfTheTooltip_AndTheLineKeepsItsBareStroke()
    {
        // Act
        var series = Write(ErasChartComponent.Build(Model(5, null, 3, 4))).GetProperty("series");

        // Assert — the week's tooltip comes from the line, which draws a symbol only under the pointer.
        series[2].GetProperty("silent").GetBoolean().Should().BeTrue();
        series[2].GetProperty("tooltip").GetProperty("show").GetBoolean().Should().BeFalse();
        series[0].GetProperty("showSymbol").GetBoolean().Should().BeFalse();
        series[0].GetProperty("data").GetArrayLength().Should().Be(4);
    }

    [Fact]
    public void ALineWithoutLoneWeeks_DrawsNoDots()
    {
        // Act
        var series = Write(ErasChartComponent.Build(Model(5, 4, null, null, 3, 4))).GetProperty("series");

        // Assert
        series.EnumerateArray().Select(item => item.GetProperty("type").GetString()).Should().Equal("line", "line");
        series[0].GetProperty("data").EnumerateArray().Select(point => point.GetProperty("value")[1].ValueKind)
            .Should().Equal(
                JsonValueKind.Number, JsonValueKind.Number, JsonValueKind.Null, JsonValueKind.Null, JsonValueKind.Number,
                JsonValueKind.Number);
    }

    private static readonly DateTime FirstWeek = new(2024, 1, 4);

    private static double WeekMs(int week) =>
        new DateTimeOffset(FirstWeek.AddDays(7 * week), TimeSpan.Zero).ToUnixTimeMilliseconds();

    private static ErasChartModel Model(params double?[] values) => new(
        "Measure",
        IsPercent: false,
        IsCount: false,
        new DateTime(2024, 1, 1),
        new DateTime(2024, 6, 1),
        [.. values.Select((value, week) => new ErasChartPoint(FirstWeek.AddDays(7 * week), value, ["Week"]))],
        [new ErasChartBand(new DateTime(2024, 1, 1), new DateTime(2024, 6, 1), "1", 1)]);

    private static ErasChartModel Model(bool isCount) => new(
        "Measure",
        IsPercent: false,
        isCount,
        new DateTime(2024, 1, 1),
        new DateTime(2024, 3, 1),
        [new ErasChartPoint(new DateTime(2024, 1, 4), 2, ["Week"])],
        [new ErasChartBand(new DateTime(2024, 1, 1), new DateTime(2024, 3, 1), "1", 1)]);
}
