using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text.Json;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

/// <summary>Draws the marks over a line or bars of three periods in a plot 300 px wide and 200 px high; the line's last
/// point is 40 px above it.</summary>
public class PartialPeriodsScriptTests
{
    private const int PlotHeightPx = 200;

    [Fact]
    public async Task OfACappedAxis_CutsTheLineAtTheTopOfThePlot_AndDrawsNoHollowPointAboveIt()
    {
        // Act
        var drawn = await DrawAsync(TitleFormatter(partial: true, capped: true));

        // Assert
        drawn.Should().BeEquivalentTo(new Drawn(SolidTop: 0, DashedTop: 0, PlainTop: null, HollowPoints: 0));
    }

    [Fact]
    public async Task OfACappedAxisWithoutAPartialPeriod_StillCutsTheLine()
    {
        // Act
        var drawn = await DrawAsync(TitleFormatter(partial: false, capped: true));

        // Assert
        drawn.Should().BeEquivalentTo(new Drawn(SolidTop: null, DashedTop: null, PlainTop: 0, HollowPoints: 0));
    }

    [Fact]
    public async Task OfAnAxisThatFitsEveryValue_LeavesTheLineAndItsHollowPointsRoomOverThePlot()
    {
        // Act
        var drawn = await DrawAsync(TitleFormatter(partial: true, capped: false));

        // Assert
        drawn.Should().BeEquivalentTo(new Drawn(SolidTop: -PlotHeightPx, DashedTop: -PlotHeightPx, PlainTop: null, HollowPoints: 1));
    }

    [Theory]
    [InlineData(0, 150, 300, "-4…150, 300…304", "150…300", 1)]
    [InlineData(-900, -300, 700, "", "-4…304", 0)]
    [InlineData(-300, 100, 700, "-4…100", "100…304", 0)]
    [InlineData(100, 700, 1300, "-4…304", "", 0)]
    [InlineData(-700, -400, -100, "-4…304", "", 0)]
    public async Task ZoomedIn_DrawsNothingOfTheLineBesideThePlot(
        int first, int second, int partialLast, string solid, string dashed, int hollowPoints)
    {
        // Act
        var clips = await RunAsync<Clips>(
            TitleFormatter(partial: true, capped: false), "line", xs: [first, second, partialLast], valuesJs: "[12, 20, 36]",
            "{ Solid: sides(paths.solid), Dashed: sides(paths.dashed), HollowPoints: series.children.length }");

        // Assert
        clips.Should().Be(new Clips(solid, dashed, hollowPoints));
    }

    [Theory]
    [InlineData("36", true)]
    [InlineData("0", false)]
    [InlineData("null", false)]
    public async Task HatchesAndOutlinesThePartialPeriodsBar_OnlyWhenItHoldsAValue(string value, bool marked)
    {
        // Act
        var bars = await RunAsync<bool[]>(
            TitleFormatter(partial: true, capped: false), "bar", xs: [0, 150, 300], valuesJs: $"[12, 20, {value}]",
            "bars.map(bar => bar.getAttribute('fill') !== null && bar.getAttribute('stroke') !== null)");

        // Assert
        bars.Should().Equal(false, false, marked);
    }

    [Fact]
    public async Task ALabelInsideAHatchedBar_IsWrittenInTheAxisColor_OnABackdropOfItsOwn()
    {
        // Act
        var label = await RunAsync<string[]>(
            TitleFormatter(partial: true, capped: false), "bar", xs: [0, 150, 300], valuesJs: "[12, 20, 36]",
            "[label.getAttribute('fill'), label.getAttribute('stroke'), label.getAttribute('paint-order')]");

        // Assert
        label.Should().Equal(AxisTextColor, ChartNeutrals.Background, "stroke");
    }

    [Theory]
    [InlineData(true, "Mar 2024 · in progress")]
    [InlineData(false, "Mar 2024")]
    public async Task ACappedAxis_KeepsThePeriodAndItsNoteInTheTooltipsTitle(bool partial, string expected)
    {
        // Act
        var title = await FormatAsync(TitleFormatter(partial, capped: true), "3");

        // Assert
        title.Should().Be(expected);
    }

    // ApexCharts encodes a series' name itself only while the formatter adds nothing to it but the colon.
    [Theory]
    [InlineData("Mar 2024", "&#60;b&#62;Eve&#60;/b&#62; · in progress: ")]
    [InlineData("Feb 2024", "&#60;b&#62;Eve&#60;/b&#62;: ")]
    public async Task ANameWithMarkup_StaysTextInTheTooltip_WithTheNoteOfItsOwnPartialPeriodAndWithout(string partialMonth, string expected)
    {
        // Arrange
        const string Name = "<b>Eve</b>";
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Period");
        MarkPartialPeriods(options, PartialPeriodMarks.PerSeries(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            [Name] = new Dictionary<string, string> { [partialMonth] = "in progress" },
        }));

        // Act
        var name = await FormatAsync(options.Tooltip.Y.Title.Formatter, $"'{Name}'", options.Tooltip.X.Formatter);

        // Assert
        name.Should().Be(expected);
    }

    /// <summary>What the formatter makes of a value over the last of three months.</summary>
    private static async Task<string> FormatAsync(string formatterJs, string valueJs, string titleFormatterJs = "null")
    {
        var tooltip = await RepositoryFiles.ReadScriptAsync("apex-tooltip.js");
        var run = await NodeRunner.RunAsync("--input-type=commonjs", $$"""
            globalThis.window = globalThis;
            {{tooltip}}
            const format = {{formatterJs}};
            console.log(JSON.stringify(format({{valueJs}}, {
                dataPointIndex: 2,
                w: { config: { tooltip: { x: { formatter: {{titleFormatterJs}} } } }, globals: { categoryLabels: ['Jan 2024', 'Feb 2024', 'Mar 2024'] } },
            })));
            """, "the tooltip's formatters are not run");
        run.ExitCode.Should().Be(0, run.Errors);
        return JsonSerializer.Deserialize<string>(run.Output) ?? "";
    }

    private static string TitleFormatter(bool partial, bool capped)
    {
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Median response (min)", xAxisTitle: "Period");
        MarkPartialPeriods(options, partial
            ? PartialPeriodMarks.ByLabel(new Dictionary<string, string> { ["Mar 2024"] = "in progress" })
            : PartialPeriodMarks.None);
        if (capped)
            CapValueAxis(options, cap: new RoundValueAxis(30, 6, 0), [("Mar 2024", 36)], value => $"{NumberFormat.Integer(value)} min");
        return options.Tooltip.X.Formatter;
    }

    /// <summary>The top of the clip each copy of the line got, null for a copy that is not there.</summary>
    private sealed record Drawn(double? SolidTop, double? DashedTop, double? PlainTop, int HollowPoints);

    /// <summary>The stretches each copy of the line shows in, left…right; the plot with its room is -4…304.</summary>
    private sealed record Clips(string Solid, string Dashed, int HollowPoints);

    private static Task<Drawn?> DrawAsync(string titleFormatterJs) => RunAsync<Drawn>(
        titleFormatterJs, "line", xs: [0, 150, 300], valuesJs: "[12, 20, 36]",
        "{ SolidTop: top(paths.solid), DashedTop: top(paths.dashed), PlainTop: top(paths.plain), HollowPoints: series.children.length }");

    private static async Task<T?> RunAsync<T>(string titleFormatterJs, string chartType, int[] xs, string valuesJs, string resultJs)
    {
        var tooltip = await RepositoryFiles.ReadScriptAsync("apex-tooltip.js");
        var script = await RepositoryFiles.ReadScriptAsync("partial-periods.js");
        var run = await NodeRunner.RunAsync("--input-type=commonjs", $$"""
            const element = attributes => ({
                attributes, children: [],
                get id() { return this.attributes.id; },
                getAttribute(name) { return name in this.attributes ? String(this.attributes[name]) : null; },
                setAttribute(name, value) { this.attributes[name] = value; },
                hasAttribute(name) { return name in this.attributes; },
                removeAttribute(name) { delete this.attributes[name]; },
                appendChild(child) { this.children.push(child); },
                querySelector(selector) { return selector === 'rect' ? this.children[0] : null; },
            });
            const handlers = {};
            globalThis.window = { apexGlobals: { onChartEvent: (event, handler) => { handlers[event] = handler; } } };
            const room = element({ x: -4, y: -4, width: 308, height: 208 });
            const defs = element({});
            defs.children.push(Object.assign(element({ id: 'gridRectMaskc' }), { children: [room] }));
            globalThis.document = {
                createElementNS: () => element({}),
                getElementById: id => defs.children.find(child => child.id === id) || null,
            };
            {{tooltip}}
            globalThis.apexTooltip = window.apexTooltip;
            {{script}}
            const format = {{titleFormatterJs}};
            const masks = format.partialPeriods ? { solid: 'nonForecastMaskc', dashed: 'forecastMaskc' } : { plain: 'gridRectMaskc' };
            const paths = Object.fromEntries(Object.entries(masks).map(([copy, mask]) => [copy, element({ 'clip-path': `url(#${mask})` })]));
            const bars = [0, 1, 2].map(j => element({ j }));
            const label = element({ fill: '#fff' });
            const series = Object.assign(element({}), {
                querySelectorAll: selector => [
                    ...Object.values(paths).filter(path => selector === `[clip-path="${path.getAttribute('clip-path')}"]`),
                    ...bars.filter(bar => ['path.apexcharts-bar-area', `path.apexcharts-bar-area[j="${bar.getAttribute('j')}"]`].includes(selector)),
                ],
            });
            handlers.mounted({
                w: {
                    config: { chart: { type: '{{chartType}}' }, series: [{}], tooltip: { x: { formatter: format } } },
                    globals: {
                        cuid: 'c', gridHeight: {{PlotHeightPx}}, colors: ['#1890ff'], seriesNames: ['Median'], series: [{{valuesJs}}],
                        categoryLabels: ['Jan 2024', 'Feb 2024', 'Mar 2024'], seriesXvalues: [{{JsonSerializer.Serialize(xs)}}], seriesYvalues: [[120, 66, -40]],
                        dom: { baseEl: { querySelector: selector => selector === 'defs' ? defs : selector.includes('datalabels') ? label : series } },
                    },
                },
            });
            const clipOf = path => document.getElementById(/#(.+)\)/.exec(path.getAttribute('clip-path'))[1]).children.map(rect => rect.attributes);
            const top = path => path ? clipOf(path)[0].y : null;
            const sides = path => clipOf(path).map(rect => `${rect.x}…${rect.x + rect.width}`).join(', ');
            console.log(JSON.stringify({{resultJs}}));
            """, "the partial period script is not run");
        run.ExitCode.Should().Be(0, run.Errors);
        return JsonSerializer.Deserialize<T>(run.Output);
    }
}
