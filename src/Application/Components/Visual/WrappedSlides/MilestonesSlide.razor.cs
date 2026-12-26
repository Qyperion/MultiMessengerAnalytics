using MultiMessengerAnalytics.Application.Models.Wrapped;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class MilestonesSlideComponent : WrappedSlideComponentBase
{
    // The planner gives this slide only to a year with the chat's milestones.
    private IReadOnlyList<WrappedYearTotal> Years => Slide.Data.Milestones!.Years;

    protected IReadOnlyList<WrappedSeries> Series =>
        [new WrappedSeries("Messages", WrappedColors.Faint, Years.Select(year => year.Messages).ToList())];

    protected IReadOnlyList<string> Labels =>
        Years.Select(year => year.Year.ToString(CultureInfo.InvariantCulture)).ToList();

    protected int CurrentIndex => Years.Count - 1;
}
