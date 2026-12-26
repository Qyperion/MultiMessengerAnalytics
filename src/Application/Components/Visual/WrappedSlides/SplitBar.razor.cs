using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class SplitBarComponent : ComponentBase
{
    [Parameter, EditorRequired] public WrappedSide Left { get; set; } = default!;
    [Parameter, EditorRequired] public WrappedSide Right { get; set; } = default!;

    [Parameter] public bool Compact { get; set; }

    protected double LeftShare { get; private set; }
    protected double RightShare { get; private set; }

    protected override void OnParametersSet() => (LeftShare, RightShare) = Shares(Left.Value, Right.Value);

    public static (double Left, double Right) Shares(double left, double right)
    {
        double total = left + right;
        if (total <= 0)
            return (50, 50);

        double share = left / total * 100;
        return (share, 100 - share);
    }

    protected static string SideStyle(WrappedSide side, double share) =>
        $"width: {WrappedCss.Number(share)}%; background: {side.Color};";

    protected static string CaptionStyle(WrappedSide side) => $"color: {side.Color};";
}
