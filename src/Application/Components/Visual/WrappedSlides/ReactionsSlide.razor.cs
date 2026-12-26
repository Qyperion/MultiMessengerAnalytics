using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class ReactionsSlideComponent : WrappedSlideComponentBase
{
    // The planner gives this slide only to a private chat.
    private WrappedPerson Partner => Slide.Data.Partner!;

    protected WrappedSide Mine => new(
        Slide.Data.Owner.ReactionsGiven,
        NumberFormat.Integer(Slide.Data.Owner.ReactionsGiven),
        WrappedColors.Owner,
        $"your reactions on {Partner.Name}’s messages");

    protected WrappedSide Theirs => new(
        Partner.ReactionsGiven,
        NumberFormat.Integer(Partner.ReactionsGiven),
        WrappedColors.Partner,
        $"{Partner.Name}’s on yours");
}
