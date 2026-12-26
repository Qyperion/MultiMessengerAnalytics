namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class YourWordsSlideComponent : WrappedSlideComponentBase
{
    protected string OwnerColor => WrappedColors.Of(Slide.Data, Slide.Data.Owner.UserId);
}
