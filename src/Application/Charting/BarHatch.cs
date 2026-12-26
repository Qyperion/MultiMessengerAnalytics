using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>The look of an ECharts bar that holds only a part of its period: hatched in the bar's color, as a partial
/// period is on the ApexCharts charts.</summary>
public static class BarHatch
{
    private const int StripePx = 2;
    private const int GapPx = 4;

    public static StaticBarItemStyleOption Of(string color) => new()
    {
        Color = ChartNeutrals.Background,
        BorderColor = color,
        BorderWidth = 1,
        Decal = new DecalObject
        {
            Color = color,
            DashArrayX = [1, 0],
            DashArrayY = [StripePx, GapPx],
            Rotation = Math.PI / 4,
            SymbolSize = 1,
        },
    };
}
