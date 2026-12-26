using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class PhotoDaySlideComponent : WrappedSlideWithLinksComponentBase
{
    protected const int TickEveryHours = 4;

    protected static readonly TimeSpan WholeDay = TimeSpan.FromDays(1);

    // The planner gives this slide only to a year with a photo day.
    protected WrappedPhotoDay PhotoDay => Slide.Data.PhotoDay!;

    protected IReadOnlyList<WrappedDot> Dots => PhotoDay.Photos
        .Select(photo => new WrappedDot(SinceDayStart(photo.Date, PhotoDay.Day, Slide.Data.DayStart), WrappedColors.Of(Slide.Data, photo.UserId)))
        .ToList();

    protected EventCallback ReadTheDay => Links?.ReadFrom(PhotoDay.FirstMessageId, "Photo day") ?? default;

    /// <summary>A photo past midnight still belongs to the day before, near its end.</summary>
    public static TimeSpan SinceDayStart(DateTime date, DateTime day, TimeSpan dayStart) => date - day.Date.Add(dayStart);
}
