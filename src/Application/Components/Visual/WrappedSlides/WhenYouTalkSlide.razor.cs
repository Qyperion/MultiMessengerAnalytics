namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class WhenYouTalkSlideComponent : WrappedSlideComponentBase
{
    protected IReadOnlyList<WrappedSeries> Series => Slide.Data.Partner is { } partner
        ?
        [
            new WrappedSeries("you", WrappedColors.Owner, Slide.Data.Owner.HourlyMessages),
            new WrappedSeries(partner.Name, WrappedColors.Partner, partner.HourlyMessages),
        ]
        : [new WrappedSeries(Slide.Data.RecipientName, WrappedColors.Owner, Slide.Data.HourlyMessages)];
}
