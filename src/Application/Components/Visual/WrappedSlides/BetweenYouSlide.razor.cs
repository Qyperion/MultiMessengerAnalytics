using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class BetweenYouSlideComponent : WrappedSlideComponentBase
{
    protected (WrappedSide Mine, WrappedSide Theirs)? Sides => Slide.Data.Partner is { } partner
        ? (SideOf(Slide.Data.Owner, WrappedPerson.OwnerLabel, WrappedColors.Owner), SideOf(partner, partner.Name, WrappedColors.Partner))
        : null;

    private static WrappedSide SideOf(WrappedPerson person, string name, string color) => new(
        person.Messages,
        NumberFormat.Integer(person.Messages),
        color,
        $"{name} · {NumberFormat.Quantity(person.Words, "word")}{LengthOf(person)}");

    private static string LengthOf(WrappedPerson person) => person.MeanMessageLength is { } length
        ? $" · {NumberFormat.Quantity((long)Math.Round(length, MidpointRounding.ToEven), "character")} a message"
        : string.Empty;
}
