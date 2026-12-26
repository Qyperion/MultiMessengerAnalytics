using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public enum WrappedDuelMode
{
    Split,
    Separate,
}

public class DuelBarComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<WrappedDuel> Rows { get; set; } = default!;
    [Parameter] public WrappedDuelMode Mode { get; set; } = WrappedDuelMode.Split;

    public static (double Left, double Right) Widths(double left, double right)
    {
        double max = Math.Max(left, right);
        return (ProportionBarComponent.Percent(left, max), ProportionBarComponent.Percent(right, max));
    }

    protected static string BarStyle(WrappedSide side, double width) =>
        $"width: {WrappedCss.Number(width)}%; background: {side.Color};";

    protected static string NameStyle(WrappedSide side) => $"color: {side.Color};";
}
