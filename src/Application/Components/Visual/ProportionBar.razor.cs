using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Styling;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ProportionBarComponent : ComponentBase
{
    [Parameter, EditorRequired] public double Value { get; set; }
    [Parameter, EditorRequired] public double Max { get; set; }

    [Parameter] public string? FillColor { get; set; }

    [Parameter] public string? TrackColor { get; set; }

    [Parameter] public string? MinHeight { get; set; }

    [Parameter] public string? Title { get; set; }

    [Parameter] public bool Grow { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    [Parameter] public string? Label { get; set; }

    /// <summary>The track's width at 1920×1080, the narrowest supported screen. With it, a label the fill cannot hold
    /// is written past the fill's end, dark; a wider screen only gives it more room there.</summary>
    [Parameter] public double? NarrowestWidthPx { get; set; }

    public static double Percent(double value, double max) =>
        max > 0 ? Math.Clamp(value * 100 / max, 0, 100) : 0;

    protected bool LabelPastFill =>
        Label is { } label && NarrowestWidthPx is { } width
        && Percent(Value, Max) is var percent
        && !BarLabel.FitsInHtmlBar(label, width * percent / 100)
        && BarLabel.FitsInHtmlBar(label, width * (100 - percent) / 100);

    private string FillWidth => $"{Percent(Value, Max).ToString("0.#", CultureInfo.InvariantCulture)}%";

    protected string? TrackStyle
    {
        get
        {
            var style = "";
            if (Grow)
                style += "flex:1 1 auto;min-width:0;";
            if (!string.IsNullOrEmpty(MinHeight))
                style += $"min-height:{MinHeight};";
            if (!string.IsNullOrEmpty(TrackColor))
                style += $"background:{TrackColor};";
            return style.Length == 0 ? null : style;
        }
    }

    protected string FillStyle
    {
        get
        {
            var style = $"width:{FillWidth};";
            if (!string.IsNullOrEmpty(FillColor))
                style += $"background:{FillColor};";
            return style;
        }
    }

    // Painted through background-clip: text, so the label's color switches exactly where the fill ends.
    protected string LabelStyle => LabelPastFill
        ? $"left:{FillWidth};color:{BarLabel.Dark};"
        : $"background-image:linear-gradient(to right,{BarLabel.ColorOn(FillColor)} {FillWidth},{BarLabel.Dark} {FillWidth});";
}
