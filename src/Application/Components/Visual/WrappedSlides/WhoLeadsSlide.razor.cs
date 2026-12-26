using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class WhoLeadsSlideComponent : WrappedSlideComponentBase
{
    // The planner gives this slide only to a private chat with conversations to share out.
    private WrappedPerson Partner => Slide.Data.Partner!;

    protected IReadOnlyList<WrappedDuel> Rows
    {
        get
        {
            var owner = Slide.Data.Owner;
            var rows = new List<WrappedDuel>
            {
                Shares("Starts a conversation after a pause", owner.ConversationsStarted, Partner.ConversationsStarted),
            };
            if (owner.ConversationsEnded + Partner.ConversationsEnded > 0)
                rows.Add(Shares("Has the last word before a pause", owner.ConversationsEnded, Partner.ConversationsEnded));
            if (owner.MeanMessageLength is { } mine && Partner.MeanMessageLength is { } theirs && mine > 0 && theirs > 0)
            {
                rows.Add(new WrappedDuel(
                    "Writes longer messages",
                    Side(mine, $"You {NumberFormat.Quantity((long)Math.Round(mine, MidpointRounding.ToEven), "character")}", WrappedColors.Owner),
                    Side(theirs, $"{Partner.Name} {NumberFormat.Integer(theirs)}", WrappedColors.Partner)));
            }

            return rows;
        }
    }

    private WrappedDuel Shares(string question, double mine, double theirs)
    {
        double total = mine + theirs;
        long ownPercent = total > 0 ? (long)Math.Round(mine / total * 100, MidpointRounding.AwayFromZero) : 50;
        return new WrappedDuel(
            question,
            Side(mine, $"You {NumberFormat.Integer(ownPercent)}%", WrappedColors.Owner),
            Side(theirs, $"{Partner.Name} {NumberFormat.Integer(100 - ownPercent)}%", WrappedColors.Partner));
    }

    private static WrappedSide Side(double value, string text, string color) => new(value, text, color);
}
