using Microsoft.AspNetCore.Components;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class WordBarsComponent : ComponentBase
{
    // Percent of the row: every bar is wide enough for its label; the counts share the rest.
    private const double MinWidth = 30;
    private const double CountedWidth = 60;

    [Parameter] public string? Title { get; set; }
    [Parameter, EditorRequired] public IReadOnlyList<WrappedBarItem> Items { get; set; } = default!;
    [Parameter] public string Color { get; set; } = WrappedColors.Owner;

    public static double BarWidth(int count, int max) =>
        MinWidth + (max > 0 ? CountedWidth * count / max : 0);

    protected string BarStyle(WrappedBarItem item, int index)
    {
        string fill = item.Color ?? Color;
        return string.Create(CultureInfo.InvariantCulture,
            $"width: {WrappedCss.Number(BarWidth(item.Count, Items.Max(other => other.Count)))}%; background: {fill}; color: {WrappedColors.TextOn(fill)}; --wr-index: {index};");
    }
}
