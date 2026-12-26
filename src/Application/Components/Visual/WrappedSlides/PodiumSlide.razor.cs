using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class PodiumSlideComponent : WrappedSlideComponentBase
{
    protected IReadOnlyList<WrappedPodiumPlace> Places => Slide.Data.People
        .Where(person => person.Messages > 0)
        .Take(StatisticsDisplayConstants.Wrapped.PodiumPlaces)
        .Select(person => new WrappedPodiumPlace(
            person.IsOwner ? WrappedPerson.OwnerLabel : person.Name,
            $"{NumberFormat.Integer(person.Messages)} · {NumberFormat.Percent(person.Share)}",
            WrappedColors.Of(Slide.Data, person.UserId)))
        .ToList();
}
