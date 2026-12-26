using AwesomeAssertions;

using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text.Json;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class BarLabelsScriptTests
{
    [Fact]
    public async Task OfAHorizontalBarChart_PutsALabelLongerThanItsBarPastTheBarsEnd_InTheAxisColor()
    {
        // Arrange — a bar of 200 px whose 30 px label fits, and one of 10 px ending at x = 10 whose label does not.
        var bars = new[] { new FakeBar(Length: 200, LabelWidth: 30), new FakeBar(Length: 10, LabelWidth: 30) };

        // Act
        var labels = await DrawAsync(stacked: false, bars);

        // Assert
        labels[0].Should().Be(new Label("100", "middle", "#ffffff"));
        labels[1].Should().Be(new Label("14", "start", "#373d3f"));
    }

    [Fact]
    public async Task OfAChartWithoutAxisLabels_WritesTheMovedLabelInTheChartsOwnTextColor()
    {
        // Act
        var labels = await DrawAsync(stacked: false, axisJs: "{}", [new FakeBar(Length: 10, LabelWidth: 30)], hasAxisLabels: false);

        // Assert
        labels.Should().ContainSingle().Which.Fill.Should().Be("#112233");
    }

    [Fact]
    public async Task OfAStackedBarChart_LeavesEveryLabelWhereApexChartsPutIt()
    {
        // Act
        var labels = await DrawAsync(stacked: true, new FakeBar(Length: 10, LabelWidth: 30));

        // Assert
        labels.Should().ContainSingle().Which.Should().Be(new Label("5", "middle", "#ffffff"));
    }

    [Fact]
    public async Task OfMirroredBars_PutsTheLeftSidesZeroLeftOfTheAxis_WhichItHasNoSignToAskFor()
    {
        // Arrange — the zero line at x = 200; the fake puts each label at half its end.
        var bars = new[] { new FakeBar(Length: 0, LabelWidth: 10, Value: 0, End: 200), new FakeBar(Length: 5, LabelWidth: 10, Value: -3, End: 195) };

        // Act
        var mirrored = await DrawAsync(stacked: true, axisJs: "{ min: -90, max: 90 }", bars);
        var stacked = await DrawAsync(stacked: true, axisJs: "{ min: 0, max: 90 }", bars);

        // Assert
        mirrored.Select(label => label.X).Should().Equal("172", "97.5");
        stacked.Select(label => label.X).Should().Equal("100", "97.5");
    }

    private sealed record FakeBar(double Length, double LabelWidth, double Value = 1, double? End = null);

    private sealed record Label(string X, string Anchor, string Fill);

    private static Task<IReadOnlyList<Label>> DrawAsync(bool stacked, params FakeBar[] bars) => DrawAsync(stacked, "{}", bars);

    private static async Task<IReadOnlyList<Label>> DrawAsync(bool stacked, string axisJs, FakeBar[] bars, bool hasAxisLabels = true)
    {
        var script = await RepositoryFiles.ReadScriptAsync("bar-labels.js");
        var run = await NodeRunner.RunAsync("--input-type=commonjs", $$"""
            const handlers = {};
            globalThis.window = { apexGlobals: { onChartEvent: (event, handler) => { (handlers[event] ??= []).push(handler); } } };
            {{script}}
            const element = attributes => ({
                attributes,
                getAttribute: name => name in attributes ? String(attributes[name]) : null,
                setAttribute: (name, value) => { attributes[name] = String(value); },
            });
            const bars = {{JsonSerializer.Serialize(bars)}}.map((bar, j) =>
                ({ bar: element({ index: 0, j, cx: bar.End ?? bar.Length, barWidth: bar.Length, val: bar.Value }), width: bar.LabelWidth }));
            const texts = bars.map(({ bar, width }) => Object.assign(
                element({ x: bar.attributes.cx / 2, 'text-anchor': 'middle', fill: '#ffffff' }),
                { textContent: '0,001', getComputedTextLength: () => width }));
            const el = {
                querySelector: selector => {
                    if (selector === '.apexcharts-xaxis-label') return {{(hasAxisLabels ? "element({ fill: '#373d3f' })" : "null")}};
                    const j = /dlJ="(\d+)"/.exec(selector);
                    return j ? texts[+j[1]] : null;
                },
                querySelectorAll: () => bars.map(({ bar }) => bar),
            };
            handlers.mounted.forEach(handler => handler({
                el,
                w: { config: { chart: { type: 'bar', foreColor: '#112233', stacked: {{(stacked ? "true" : "false")}} }, plotOptions: { bar: { horizontal: true } }, dataLabels: { enabled: true, offsetX: 28 }, yaxis: [{{axisJs}}] } },
            }));
            console.log(JSON.stringify(texts.map(text => ({
                X: text.getAttribute('x'), Anchor: text.getAttribute('text-anchor'), Fill: text.getAttribute('fill') }))));
            """, "the bar label script is not run");
        run.ExitCode.Should().Be(0, run.Errors);
        return JsonSerializer.Deserialize<Label[]>(run.Output) ?? [];
    }
}
