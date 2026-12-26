using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class BiggestDaySlideComponent : WrappedSlideWithLinksComponentBase
{
    // The planner gives this slide only to a year with a biggest day.
    protected WrappedDay Day => Slide.Data.PersonalCalendar.BiggestDay!;

    protected EventCallback ReadTheDay => Links?.ReadFrom(Day.FirstMessageId, "Biggest day") ?? default;

    protected string Legend => Slide.Streak is { } streak
        ? $"the biggest day, outlined — the {NumberFormat.Integer(streak.PeriodDuration)}-day streak."
        : "the biggest day.";
}
