using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class LateNightSlideComponent : WrappedSlideComponentBase
{
    // The planner gives this slide only to a year with nights past midnight.
    private WrappedNightTalks NightTalks => Slide.Data.NightTalks!;

    protected TimeSpan NightEnd => NightTalks.End;

    protected IReadOnlyList<WrappedNight> Nights => NightTalks.BusiestNights
        .Select(night => new WrappedNight(
            NightLabel(night.Day),
            night.Messages.Select(message => new WrappedDot(message.Time, WrappedColors.Of(Slide.Data, message.UserId))).ToList()))
        .ToList();

    public static string NightLabel(DateTime day)
    {
        var next = day.AddDays(1);
        return next.Month == day.Month
            ? $"{day.Day.ToString(CultureInfo.InvariantCulture)} – {PeriodLabel.DayAndMonth(next)}"
            : $"{PeriodLabel.DayAndMonth(day)} – {PeriodLabel.DayAndMonth(next)}";
    }
}
