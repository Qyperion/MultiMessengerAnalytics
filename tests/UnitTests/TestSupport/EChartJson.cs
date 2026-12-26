using AwesomeAssertions;

using BlazorECharts.Options;
using BlazorECharts.Serialization;
using BlazorECharts.WordCloud;

using MultiMessengerAnalytics.Application.Charting;

using System.Text.Json;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>Writes chart options as the circuit sends them: a value outside an ECharts literal union throws here, ending the circuit.</summary>
internal static class EChartJson
{
    public static JsonElement Write(ChartOptions? options)
    {
        options.Should().NotBeNull();
        var context = OptionMetadata.CreateContext();
        WordCloudTypeRegistration.Register(context);
        return OptionSerializer.Serialize(options!, context).Json;
    }

    public static IEnumerable<string?> TooltipLines(JsonElement item) =>
        item.GetProperty(ChartCallbacks.TooltipLinesField).EnumerateArray().Select(line => line.GetString());
}
