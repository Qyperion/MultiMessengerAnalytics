using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Settings;

/// <summary>A pick lands in <see cref="Choices"/> first, then raises its event.</summary>
public class TimeAndFormatRowsComponent : ComponentBase
{
    [Parameter, EditorRequired] public TimeAndFormatChoices Choices { get; set; } = default!;

    [Parameter] public EventCallback TimeZoneChanged { get; set; }

    [Parameter] public EventCallback ZonePeriodsChanged { get; set; }

    [Parameter] public EventCallback RegionalFormatChanged { get; set; }

    [Parameter] public EventCallback DayStartHourChanged { get; set; }

    protected static IReadOnlyList<UserTimeZone> TimeZones => UserTimeZone.All;

    protected static IReadOnlyList<int> DayStartHours { get; } = [.. Enumerable.Range(0, 24)];

    protected static string FormatHour(int hour) => ClockFormat.Hour(hour);

    protected Task OnTimeZoneChanged() => TimeZoneChanged.InvokeAsync();

    protected Task OnRegionalFormatChanged() => RegionalFormatChanged.InvokeAsync();

    protected Task OnDayStartHourChanged() => DayStartHourChanged.InvokeAsync();
}
