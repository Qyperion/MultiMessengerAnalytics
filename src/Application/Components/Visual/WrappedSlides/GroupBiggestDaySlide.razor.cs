using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class GroupBiggestDaySlideComponent : WrappedSlideWithLinksComponentBase
{
    // The planner gives this slide only to a year with a biggest day.
    protected WrappedDay Day => Slide.Data.Calendar.BiggestDay!;

    protected IReadOnlyCollection<DateTime> OwnDays =>
        Slide.Data.OwnerCalendar?.Days.Select(day => day.Day).ToList() ?? [];

    protected string Legend => OwnDays.Count > 0 ? "the biggest day, outlined — the days you wrote." : "the biggest day.";

    protected EventCallback ReadTheDay => Links?.ReadFrom(Day.FirstMessageId, "The group’s biggest day") ?? default;
}
