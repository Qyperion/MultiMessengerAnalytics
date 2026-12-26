using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class YearLinesComponent : ComponentBase
{
    public const double Width = 1600;
    public const double Height = 420;

    private const double PadLeft = 70;
    private const double PadRight = 40;
    private const double PadTop = 56;
    private const double PadBottom = 50;
    private const int MaxSteps = 4;
    private const double LegendGap = 250;

    [Parameter, EditorRequired] public WrappedYearLine Current { get; set; } = default!;
    [Parameter, EditorRequired] public WrappedYearLine Previous { get; set; } = default!;

    [Parameter] public int? PeakIndex { get; set; }

    protected sealed record GridLine(string X1, string X2, string Y, string LabelX, string Label);

    protected IReadOnlyList<GridLine> GridLines { get; private set; } = [];
    private int _top;

    protected static string ViewBox => string.Create(CultureInfo.InvariantCulture, $"0 0 {Width} {Height}");
    protected string AriaLabel => $"{Current.Name} by month";

    protected override void OnParametersSet()
    {
        int max = Current.Months.Concat(Previous.Months).Max() ?? 0;
        var (step, top) = Scale(max);
        _top = top;
        GridLines = Enumerable.Range(0, top / step + 1)
            .Select(index => index * step)
            .Select(value => new GridLine(
                WrappedCss.Number(PadLeft), WrappedCss.Number(Width - PadRight), YOf(value),
                WrappedCss.Number(PadLeft - 14), NumberFormat.Integer(value)))
            .ToList();
    }

    public static (int Step, int Top) Scale(int max)
    {
        if (max <= 0)
            return (1, 1);

        for (int magnitude = 1; ; magnitude *= 10)
        {
            foreach (int factor in (int[])[1, 2, 5])
            {
                int step = factor * magnitude;
                int steps = (max + step - 1) / step;
                if (steps <= MaxSteps)
                    return (step, steps * step);
            }
        }
    }

    public static double X(int index, int count) =>
        count <= 1 ? PadLeft : PadLeft + index * (Width - PadLeft - PadRight) / (count - 1);

    public static double Y(int value, int top) =>
        Height - PadBottom - (double)value / top * (Height - PadBottom - PadTop);

    protected string XOf(int index) => WrappedCss.Number(X(index, Current.Months.Count));
    protected string YOf(int value) => WrappedCss.Number(Y(value, _top));
    protected string PeakLabelY(int value) => WrappedCss.Number(Y(value, _top) - 22);
    protected static string AxisLabelY => WrappedCss.Number(Height - 12);
    protected static string LegendX => WrappedCss.Number(PadLeft + 10);
    protected static string PreviousLegendX => WrappedCss.Number(PadLeft + 10 + LegendGap);
    protected static string LegendTextX(int index) => WrappedCss.Number(PadLeft + 40 + index * LegendGap);
    protected static string LegendSwatchY => WrappedCss.Number(17);
    protected static string LegendY => WrappedCss.Number(20);

    protected static IReadOnlyList<(int Month, int Messages)> PointsOf(WrappedYearLine line) =>
        [.. line.Months.Index().Where(month => month.Item is not null).Select(month => (month.Index, month.Item ?? 0))];

    protected string PathOf(WrappedYearLine line) => string.Join(' ', PointsOf(line).Select((point, index) =>
        $"{(index == 0 ? 'M' : 'L')}{XOf(point.Month)},{YOf(point.Messages)}"));

    protected static string StrokeStyle(WrappedYearLine line) => $"stroke: {line.Color};";
    protected static string FillStyle(WrappedYearLine line) => $"fill: {line.Color};";

    protected static string LabelOf(int index) => CalendarNames.ShortMonths[index];
}
