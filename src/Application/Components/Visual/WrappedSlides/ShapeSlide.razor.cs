using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class ShapeSlideComponent : WrappedSlideComponentBase
{
    protected IReadOnlyList<WrappedSeries> Series => Slide.Data.Partner is { } partner
        ?
        [
            new WrappedSeries(WrappedPerson.OwnerLabel, WrappedColors.Owner, Slide.Data.Owner.MonthlyMessages),
            new WrappedSeries(partner.Name, WrappedColors.Partner, partner.MonthlyMessages),
        ]
        : [new WrappedSeries(Slide.Data.RecipientName, WrappedColors.Group, Slide.Data.MonthlyMessages)];
}
