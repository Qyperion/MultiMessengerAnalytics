using AwesomeAssertions;

using BlazorECharts.Values;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public partial class ChartCallbacksTests
{
    [Fact]
    public void EveryCallback_IsExportedByItsModule()
    {
        // Arrange
        var callbacks = Callbacks();

        // Act
        var missing = callbacks
            .Where(callback => !ExportsOf(callback.ModuleUrl ?? "").Contains(callback.ExportName ?? ""))
            .Select(callback => $"{callback.ModuleUrl}: {callback.ExportName}")
            .ToList();

        // Assert
        callbacks.Should().NotBeEmpty();
        missing.Should().BeEmpty();
    }

    // A syntax error fails neither the build nor the export check: it only leaves every chart that takes a callback
    // from the module blank in the browser.
    [Fact]
    public async Task EveryCallbackModule_ParsesAsAnEsModule()
    {
        // Arrange
        var modules = Callbacks().Select(callback => callback.ModuleUrl ?? "").Distinct().ToList();

        // Act
        var failures = new List<string>();
        foreach (var module in modules)
        {
            var source = await File.ReadAllTextAsync(ModulePath(module), TestContext.Current.CancellationToken);
            var check = await NodeRunner.RunAsync(
                "--check --input-type=module", source, "the chart callback modules are not syntax-checked");
            if (check.ExitCode != 0)
                failures.Add($"{module}:{Environment.NewLine}{check.Errors}");
        }

        // Assert
        modules.Should().NotBeEmpty();
        failures.Should().BeEmpty();
    }

    [Fact]
    public async Task MonthOfDate_NamesAMonthAtItsFirstDayAlone_AsTheAxisAlsoLabelsItsEnds()
    {
        // Arrange
        double first = ChartTime.AxisMs(new DateTime(2026, 5, 1)), end = ChartTime.AxisMs(new DateTime(2026, 5, 14, 7, 0, 0));

        // Act
        var labels = await CallAsync(string.Create(CultureInfo.InvariantCulture, $"[monthOfDate({first}), monthOfDate({end})]"));

        // Assert
        labels.Should().Equal("May 2026", "");
    }

    [Fact]
    public async Task ShareTooltips_WriteATinyShareAsTheTablesDo_NeverAsNone()
    {
        // Act
        var texts = await CallAsync("""
            [
                hourShareTooltip({ marker: '', seriesName: 'Alice', dataIndex: 3, value: 0.004 }),
                chatTileTooltip({ name: 'Alice', value: [4, 0.004] }),
                chatTileTooltip({ name: 'Bob', value: [90000, 99.996] }),
            ]
            """);

        // Assert
        texts.Should().Equal(
            "Alice · 03:00 — <b><0.01%</b>", "<b>Alice</b>: 4 messages · <0.01%", "<b>Bob</b>: 90,000 messages · 100.00%");
    }

    [Fact]
    public async Task EveryTooltip_WritesANameAsText()
    {
        // Act
        var texts = await CallAsync("""
            ((name, lines) => [
                monthStream([{ marker: '', seriesName: name, value: [0, 3], axisValue: 0 }]),
                weekdayHourTooltip({ marker: '', seriesName: name, name: 'Mon', value: 3 }),
                hourShareTooltip({ marker: '', seriesName: name, dataIndex: 3, value: 4 }),
                hourShareTooltip({ marker: '', seriesName: '', dataIndex: 3, value: 4, data: lines }),
                utcMonthMessages([{ value: [0, 3], data: lines }]),
                waterfallStep([{ seriesType: 'line', data: lines }]),
                wordPlace({ seriesName: name, value: [2024, 1, 3] }),
                placeInPeriod({ seriesName: name, value: ['2024', 1, 3] }),
                memberLines({ seriesName: name, data: null }),
                titledLines({ data: lines }),
                axisLines([{ data: lines }]),
                buttonTitle({ title: name }),
                chatTileTooltip({ name, value: [3, 4] }),
            ])('<i>Eve</i>', { tooltipLines: ['<i>Eve</i>'] })
            """);

        // Assert
        texts.Should().HaveCount(13).And.OnlyContain(text => text.Contains("&#60;i&#62;Eve&#60;/i&#62;") && !text.Contains("<i>"));
    }

    private static async Task<string[]> CallAsync(string arrayJs)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var regionalFormat = await RepositoryFiles.ReadScriptAsync("regional-format.js");
        var tooltip = await RepositoryFiles.ReadScriptAsync("apex-tooltip.js");
        var callbacks = await File.ReadAllTextAsync(ModulePath(ChartCallbacks.MonthOfDate.ModuleUrl ?? ""), cancellation);
        var run = await NodeRunner.RunAsync("--input-type=module", $$"""
            globalThis.window = globalThis;
            globalThis.apexGlobals = { set: function () {} };
            globalThis.document = { documentElement: { getAttribute: function () { return 'en-US'; } } };
            {{regionalFormat}}
            {{tooltip}}
            {{callbacks}}
            console.log(JSON.stringify({{arrayJs}}));
            """, "the chart callbacks are not run");
        run.ExitCode.Should().Be(0, run.Errors);
        return JsonSerializer.Deserialize<string[]>(run.Output) ?? [];
    }

    [Fact]
    public void ChatTileLabelLayout_MeasuresWithTheTreemapsOwnLabelNumbers()
    {
        // Arrange
        var source = File.ReadAllText(ModulePath(ChartCallbacks.ChatTileLabelLayout.ModuleUrl ?? ""));

        // Act
        var numbers = ChatTileLabelNumbers().Match(source);

        // Assert
        numbers.Success.Should().BeTrue();
        int.Parse(numbers.Groups["fontSize"].Value, CultureInfo.InvariantCulture).Should().Be(ChatTreemapComponent.LabelFontSize);
        int.Parse(numbers.Groups["lineHeight"].Value, CultureInfo.InvariantCulture).Should().Be(ChatTreemapComponent.LabelLineHeight);
        int.Parse(numbers.Groups["padding"].Value, CultureInfo.InvariantCulture).Should().Be(ChatTreemapComponent.LabelPaddingPx);
        source.Should().Contain($"CHAT_TILE_FONT_FAMILY = '{EChartSaving.FontFamily}'", "the label is measured in the font it is drawn in");
        source.Should().Contain($"CHAT_TILE_COUNT_OPEN = '\\n{{{ChatTreemapComponent.CountRichKey}|'");
    }

    [GeneratedRegex(@"CHAT_TILE_LABEL = \{ fontSize: (?<fontSize>\d+), lineHeight: (?<lineHeight>\d+), padding: (?<padding>\d+) \}")]
    private static partial Regex ChatTileLabelNumbers();

    private static List<JsFunction> Callbacks() => typeof(ChartCallbacks).GetProperties(BindingFlags.Public | BindingFlags.Static)
        .Select(property => property.GetValue(null))
        .OfType<JsFunction>()
        .ToList();

    private static string ModulePath(string moduleUrl) =>
        RepositoryFiles.PathOf("src", "Application", "wwwroot", moduleUrl);

    private static HashSet<string> ExportsOf(string moduleUrl) =>
        [.. ExportedFunction().Matches(File.ReadAllText(ModulePath(moduleUrl))).Select(match => match.Groups["name"].Value)];

    [GeneratedRegex(@"^export function (?<name>\w+)", RegexOptions.Multiline)]
    private static partial Regex ExportedFunction();
}
