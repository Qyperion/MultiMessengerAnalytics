using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class WordsSlideComponent : WrappedSlideComponentBase
{
    private const int ShownExclusiveWords = 4;

    // The planner gives this slide only to a private chat whose two sides both have their words.
    protected WrappedPerson Partner => Slide.Data.Partner!;

    protected string OwnExclusive => ExclusiveOf(Slide.Data.Owner);
    protected string TheirExclusive => ExclusiveOf(Partner);

    private static string ExclusiveOf(WrappedPerson person) =>
        string.Join(" · ", person.ExclusiveWords.Take(ShownExclusiveWords).Select(word => word.Word));
}
