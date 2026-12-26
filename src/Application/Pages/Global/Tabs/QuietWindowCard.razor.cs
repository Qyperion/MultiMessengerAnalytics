using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public sealed record QuietWindowRow(int Year, int Nights, string QuietFrom, string WritesAgain, string Length);

public class QuietWindowCardComponent : ComponentBase
{
    [Parameter, EditorRequired] public OwnerQuietWindow QuietWindow { get; set; } = new([]);

    [Parameter, EditorRequired] public DayBoundary DayBoundary { get; set; } = DayBoundary.Default;

    protected static string QuietWindowHint => MetricHelp.Hint(MetricKey.QuietWindow);

    protected const string MediansNote =
        "Each of the three figures is a median of its own over the nights, so the typical length need not equal the " +
        "time between the two clock times.";

    protected string ClockOf(double minuteFromDayStart)
    {
        int minutes = (int)Math.Round(minuteFromDayStart, MidpointRounding.ToEven) + DayBoundary.StartHour * 60;
        int minuteOfDay = ((minutes % OwnerQuietWindow.MinutesPerDay) + OwnerQuietWindow.MinutesPerDay) % OwnerQuietWindow.MinutesPerDay;
        return DateFormat.Time(DateTime.MinValue.AddMinutes(minuteOfDay));
    }

    protected static string LengthOf(double minutes) => DurationFormat.FromMinutes(minutes);

    private string WindowOf(QuietWindowFigures figures) =>
        $"{ClockOf(figures.QuietFromMinute)} – {ClockOf(figures.WritesAgainMinute)} ({LengthOf(figures.DurationMinutes)}, " +
        $"{NumberFormat.Quantity(figures.NightsCount, "night")})";

    protected string? WeekLine
    {
        get
        {
            if (QuietWindow.Weekdays is not { } weekdays || QuietWindow.Weekends is not { } weekends
                || QuietWindow.WeekendShiftMinutes is not { } shiftMinutes)
                return null;

            string shift = (int)Math.Round(shiftMinutes, MidpointRounding.ToEven) switch
            {
                > 0 and var later => $"the weekend window is centered {LengthOf(later)} later",
                < 0 and var earlier => $"the weekend window is centered {LengthOf(-earlier)} earlier",
                _ => "the weekend window is centered where the weekday one is",
            };
            return $"Weekdays: {WindowOf(weekdays)} · Weekends: {WindowOf(weekends)} · {shift}.";
        }
    }

    protected IReadOnlyList<QuietWindowRow> Rows =>
    [
        .. QuietWindow.ByYear.Select(year => new QuietWindowRow(
            year.Year,
            year.Figures.NightsCount,
            ClockOf(year.Figures.QuietFromMinute),
            ClockOf(year.Figures.WritesAgainMinute),
            LengthOf(year.Figures.DurationMinutes))),
    ];
}
