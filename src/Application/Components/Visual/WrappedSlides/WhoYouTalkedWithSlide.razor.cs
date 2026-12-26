using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class WhoYouTalkedWithSlideComponent : WrappedSlideComponentBase
{
    // The planner gives this slide only to a group's year that tells about the owner.
    private WrappedGroupYear InGroup => Slide.Data.InGroup!;

    protected IReadOnlyList<WrappedBarItem> Repliers => BarsOf(InGroup.Repliers);
    protected IReadOnlyList<WrappedBarItem> RepliedTo => BarsOf(InGroup.RepliedTo);

    private List<WrappedBarItem> BarsOf(IReadOnlyList<WrappedMemberCount> members) => members
        .Take(StatisticsDisplayConstants.Wrapped.PodiumPlaces)
        .Select(member => new WrappedBarItem(member.Name, member.Count, WrappedColors.Of(Slide.Data, member.UserId)))
        .ToList();
}
