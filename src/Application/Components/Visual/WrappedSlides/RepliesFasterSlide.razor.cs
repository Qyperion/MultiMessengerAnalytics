using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Services.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class RepliesFasterSlideComponent : WrappedSlideComponentBase
{
    // The planner gives this slide only to a private chat with both sides' typical answers.
    protected IReadOnlyList<WrappedDuel> Rows
    {
        get
        {
            var partner = Slide.Data.Partner!;
            return [new WrappedDuel(string.Empty, SideOf(Slide.Data.Owner, WrappedPerson.OwnerLabel, WrappedColors.Owner), SideOf(partner, partner.Name, WrappedColors.Partner))];
        }
    }

    private WrappedSide SideOf(WrappedPerson person, string name, string color)
    {
        var median = WrappedSlidePlanner.AnswerTime(person.ConversationalReplyMedian ?? TimeSpan.Zero, Slide.Data.TimesToTheSecond);
        return new WrappedSide(median.TotalSeconds, WrappedSlidePlanner.AnswerTimeText(median, Slide.Data.TimesToTheSecond), color, name);
    }
}
