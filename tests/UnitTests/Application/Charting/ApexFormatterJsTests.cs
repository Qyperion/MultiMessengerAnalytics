using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text.Json;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ApexFormatterJsTests
{
    [Fact]
    public async Task PercentUpToDecimalsFloored_WritesAValueUnderTheLastDecimalAsBelowIt_AndAZeroAsZero()
    {
        // Act
        var labels = await FormatAsync(ApexFormatterJs.PercentUpToDecimalsFloored(1), [0, 0.04, 0.0833, 0.1, 0.25, 6.5, 12.34, -0.04]);

        // Assert
        labels.Should().Equal("0%", "<0.1%", "<0.1%", "0.1%", "0.3%", "6.5%", "12.3%", "−<0.1%");
    }

    [Fact]
    public async Task PercentFixedFloored_KeepsItsDecimals_AndWritesAZeroBare()
    {
        // Act
        var labels = await FormatAsync(ApexFormatterJs.PercentFixedFloored(2), [0, 0.004, 5, 41.77]);

        // Assert
        labels.Should().Equal("0%", "<0.01%", "5.00%", "41.77%");
    }

    [Fact]
    public async Task ShareTooltips_WriteATinyShareAsTheTablesDo_NeverAsNone()
    {
        // Act
        var shares = await FormatAsync(ApexFormatterJs.PercentTooltip, [0, 0.004, 12.5]);
        var ofTotal = await FormatAsync(ApexFormatterJs.Number(ApexChartOptionsFactory.ValueWithShareTooltipJs(90_000)), [4, 45_000]);

        // Assert
        shares.Should().Equal("0%", "<0.01%", "12.50%");
        ofTotal.Should().Equal("4 · <0.01%", "45,000 · 50.00%");
    }

    [Fact]
    public async Task PercentAxes_NameNoTickPastAHundred_WhichIsRoomForALabel()
    {
        // Act
        var ticks = await FormatAsync(ApexFormatterJs.PercentAxis, [0, 12.5, 100, 120]);
        var mirroredTicks = await FormatAsync(ApexFormatterJs.MagnitudePercentAxis, [-110, -100, 0, 50, 110]);

        // Assert
        ticks.Should().Equal("0%", "12.5%", "100%", "");
        mirroredTicks.Should().Equal("", "100%", "0%", "50%", "");
    }

    [Fact]
    public async Task MagnitudePercentLabel_NamesATinyShareAndAZeroApart_OnEitherSideOfTheAxis()
    {
        // Act
        var labels = await FormatAsync(ApexFormatterJs.MagnitudePercentLabel, [-41.2, 0.04, -0.04, 0]);

        // Assert
        labels.Should().Equal("41.2%", "<0.1%", "<0.1%", "0%");
    }

    [Fact]
    public async Task MagnitudeCsvValue_IsAPlainNumber_AndAMissingOneStaysEmpty()
    {
        // Act
        var cells = await FormatAsync($"(val => String(({ApexFormatterJs.MagnitudeCsvValue})(val)))", [-1540, 41.25, 0]);
        var missing = await FormatAsync($"(() => ({ApexFormatterJs.MagnitudeCsvValue})(null))", [0]);

        // Assert
        cells.Should().Equal("1540", "41.25", "0");
        missing.Should().Equal("");
    }

    [Fact]
    public async Task Durations_ReadAsTheTablesWriteThem_AndAMinutesAxisStartsAtZero()
    {
        // Act
        var seconds = await FormatAsync(ApexFormatterJs.SecondsAsDuration, [0, 50, 118, 3600]);
        var minutes = await FormatAsync(ApexFormatterJs.MinutesAsDuration, [0, 3]);
        var minuteTicks = await FormatAsync(ApexFormatterJs.MinutesAsDurationTick, [0, 1, 60]);

        // Assert
        seconds.Should().Equal("0s", "50s", "1m 58s", "1h");
        minutes.Should().Equal("<1m", "3m");
        minuteTicks.Should().Equal("0s", "1m", "1h");
    }

    [Fact]
    public async Task CountWithShareOfRow_WritesTheCountThenItsShareOfTheStackedRow()
    {
        // Arrange — two series over two rows; the second one holds under a quarter of a percent of the first row.
        var options = "{ w: { globals: { seriesPercent: [[99.76, 40], [0.24, 60]] } }, seriesIndex: 1, dataPointIndex: 0 }";

        // Act
        var label = await FormatAsync(ApexFormatterJs.CountWithShareOfRow, [1], options);

        // Assert
        label.Should().Equal("1 · 0.2%");
    }

    [Fact]
    public async Task FullCategoryName_IsWrittenForTheTooltipsHtml_SoAnAngleBracketStaysInTheName()
    {
        // Arrange
        var options = "{ w: { config: { series: [{ data: [{ x: 'Team <dev> & Co' }] }] } }, seriesIndex: 0, dataPointIndex: 0 }";

        // Act
        var title = await FormatAsync(ApexFormatterJs.FullCategoryName, [1], options);

        // Assert
        title.Should().Equal("Team &#60;dev&#62; &#38; Co");
    }

    [Fact]
    public async Task ActivityStripsTooltip_WritesTheRowsNameAsText()
    {
        // Arrange
        var strips = ActivityStrips.Of(
            ActivityChartGrouping.Month, [new DateTime(2024, 1, 1)], [new ActivityStripSource("<b>Eve</b>", new DateTime(2024, 1, 1), [3])]);
        var options = ApexChartOptionsFactory.CreateActivityStripsOptions<ActivityStripCell>(strips);
        var hovered = "{ w: { config: { series: [{ name: '<b>Eve</b>', data: [{ x: 'Jan 2024', y: 3 }] }] } }, seriesIndex: 0, dataPointIndex: 0 }";

        // Act — a custom tooltip takes only what is hovered.
        var card = await FormatAsync($"((_, opts) => ({options.Tooltip.Custom.Single()})(opts))", [0], hovered);

        // Assert
        card.Should().ContainSingle().Which.Should().Contain(">&#60;b&#62;Eve&#60;/b&#62;</div>").And.Contain("Jan 2024: <b>3 messages</b>");
    }

    private static async Task<IReadOnlyList<string>> FormatAsync(string formatterJs, double[] values, string optionsJs = "undefined")
    {
        var regionalFormat = await RepositoryFiles.ReadScriptAsync("regional-format.js");
        var tooltip = await RepositoryFiles.ReadScriptAsync("apex-tooltip.js");
        var script = $$"""
            globalThis.window = globalThis;
            globalThis.apexGlobals = { set: function () {} };
            globalThis.document = { documentElement: { getAttribute: function () { return 'en-US'; } } };
            {{regionalFormat}}
            {{tooltip}}
            const format = {{formatterJs}};
            console.log(JSON.stringify({{JsonSerializer.Serialize(values)}}.map(value => format(value, {{optionsJs}}))));
            """;

        var run = await NodeRunner.RunAsync("--input-type=commonjs", script, "the chart formatters are not run");
        run.ExitCode.Should().Be(0, run.Errors);
        return JsonSerializer.Deserialize<string[]>(run.Output) ?? [];
    }
}
