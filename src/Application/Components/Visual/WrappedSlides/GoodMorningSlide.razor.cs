using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class GoodMorningSlideComponent : WrappedSlideComponentBase
{
    // The planner gives this slide only to a private chat.
    protected IReadOnlyList<WrappedDuel> Rows
    {
        get
        {
            var owner = Slide.Data.Owner;
            var partner = Slide.Data.Partner!;
            return
            [
                Days("Writes first that day", owner.DaysOpened, partner.DaysOpened, partner.Name),
                Days("Writes last that day", owner.DaysClosed, partner.DaysClosed, partner.Name),
            ];
        }
    }

    private static WrappedDuel Days(string question, int mine, int theirs, string partnerName) => new(
        question,
        new WrappedSide(mine, $"You {NumberFormat.Integer(mine)}", WrappedColors.Owner),
        new WrappedSide(theirs, $"{partnerName} {NumberFormat.Integer(theirs)}", WrappedColors.Partner));
}
