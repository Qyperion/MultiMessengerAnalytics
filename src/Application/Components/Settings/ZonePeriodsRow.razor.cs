using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Components.Settings;

/// <summary>An edit lands in <see cref="Choices"/> first and is checked there, then raises <see cref="Changed"/>.</summary>
public class ZonePeriodsRowComponent : ComponentBase
{
    [Parameter, EditorRequired] public ZonePeriodChoices Choices { get; set; } = default!;

    [Parameter] public EventCallback Changed { get; set; }

    protected static IReadOnlyList<UserTimeZone> TimeZones => UserTimeZone.All;

    protected static string[] DaysPlaceholder { get; } = ["First day", "Last day"];

    protected void Add() => Choices.Add();

    protected Task Remove(ZonePeriodChoice row)
    {
        Choices.Remove(row);
        return Changed.InvokeAsync();
    }

    // The picker reports a pick only once both ends are set, each at midnight.
    protected Task OnDaysPicked(ZonePeriodChoice row, DateRangeChangedEventArgs<DateTime?[]> change)
    {
        if (change.Dates is not [{ } first, { } last])
            return Task.CompletedTask;

        row.Days = [first.Date, last.Date];
        return Changed.InvokeAsync();
    }

    protected Task OnZonePicked(ZonePeriodChoice row, string? timeZoneId)
    {
        row.TimeZoneId = timeZoneId;
        return Changed.InvokeAsync();
    }
}
