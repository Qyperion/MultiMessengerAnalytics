using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class HourTicksComponent : ComponentBase
{
    private const int HoursInDay = 24;

    [Parameter] public TimeSpan Start { get; set; }

    [Parameter, EditorRequired] public TimeSpan Length { get; set; }

    [Parameter] public int EveryHours { get; set; } = 1;

    public readonly record struct Tick(double Left, string Label);

    protected IReadOnlyList<Tick> Ticks { get; private set; } = [];

    protected override void OnParametersSet() => Ticks = TicksOf(Start, Length, EveryHours);

    public static IReadOnlyList<Tick> TicksOf(TimeSpan start, TimeSpan length, int everyHours)
    {
        if (length <= TimeSpan.Zero || everyHours <= 0)
            return [];

        int steps = (int)(length.TotalHours / everyHours);
        return Enumerable.Range(0, steps + 1)
            .Select(step => step * everyHours)
            .Select(hours => new Tick(
                hours * 100 / length.TotalHours,
                ClockFormat.Hour((start.Hours + hours) % HoursInDay)))
            .ToList();
    }

    protected static string TickStyle(Tick tick) => $"left: {WrappedCss.Number(tick.Left)}%;";
}
