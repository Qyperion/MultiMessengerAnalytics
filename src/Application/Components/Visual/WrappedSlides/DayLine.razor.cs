using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class DayLineComponent : ComponentBase
{
    // Percent of the day, so a short conversation still shows.
    private const double MinBlockWidth = 0.6;

    [Parameter, EditorRequired] public DateTime Start { get; set; }
    [Parameter, EditorRequired] public DateTime End { get; set; }

    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    [Parameter] public TimeSpan DayStart { get; set; }

    private (double Left, double Width) _span;

    protected string BlockStyle => $"left: {WrappedCss.Number(_span.Left)}%; width: {WrappedCss.Number(_span.Width)}%;";

    protected string LabelStyle => $"left: {WrappedCss.Number(_span.Left + _span.Width / 2)}%; {WrappedCss.Order(3)}";

    protected override void OnParametersSet() => _span = Span(Start, End, DayStart);

    /// <summary>Percent of the day from <paramref name="dayStart"/>, cut at the day's end.</summary>
    public static (double Left, double Width) Span(DateTime start, DateTime end, TimeSpan dayStart)
    {
        double hoursIn = ((start.TimeOfDay - dayStart).TotalHours % 24 + 24) % 24;
        double left = hoursIn / 24 * 100;
        double width = Math.Min((end - start).TotalHours / 24 * 100, 100 - left);
        return (left, Math.Max(width, MinBlockWidth));
    }
}
