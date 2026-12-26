namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class CornerOfTheInternetSlideComponent : WrappedSlideComponentBase
{
    protected IReadOnlyList<WrappedBarItem> Sites => Slide.Data.TopSites
        .Select((site, index) => new WrappedBarItem(site.Host, site.Links, index == 0 ? WrappedColors.Peak : null))
        .ToList();
}
