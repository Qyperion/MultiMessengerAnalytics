using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Charts;

public class MirroredBarChartComponent : ComponentBase
{
    /// <summary>Kept by the caller between renders: a new instance redraws the chart.</summary>
    [Parameter, EditorRequired] public MirroredBars Bars { get; set; } = default!;

    /// <summary>The left person's, then the right one's.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<string> Colors { get; set; } = [];

    [Parameter, EditorRequired] public string CategoryAxisTitle { get; set; } = string.Empty;
    [Parameter, EditorRequired] public string ValueAxisTitle { get; set; } = string.Empty;
    [Parameter] public bool Percent { get; set; }
    [Parameter] public bool EmojiCategories { get; set; }

    protected ApexChartOptions<MirroredBarPoint> Options { get; private set; } = new();

    protected int Height => ApexChartOptionsFactory.MirroredBarChartHeight(Bars.Rows, EmojiCategories);

    private readonly ReferenceCached<
        (MirroredBars Bars, string Colors, string CategoryAxisTitle, string ValueAxisTitle, bool Percent, bool EmojiCategories),
        ApexChartOptions<MirroredBarPoint>> _options = new();

    protected override void OnParametersSet() => Options = _options.Get(
        (Bars, string.Join('|', Colors), CategoryAxisTitle, ValueAxisTitle, Percent, EmojiCategories),
        _ => ApexChartOptionsFactory.CreateMirroredBarOptions<MirroredBarPoint>(
            [.. Colors], CategoryAxisTitle, ValueAxisTitle, (double)Bars.Peak, Percent, EmojiCategories));
}
