using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Votes">The option's voters and their share of the poll's voters; the voters alone where nobody voted,
/// a dash where the source gave no results.</param>
/// <param name="BarWidth">A CSS width: the option's share of the poll's voters.</param>
public sealed record PollOptionBar(string Text, string Votes, string BarWidth, bool IsOwnerChoice);

/// <summary>A poll's options as a poll draws them: a bar per option, long as the share of the voters who chose it.</summary>
public static class PollOptionBars
{
    public static IReadOnlyList<PollOptionBar> Of(Poll poll) =>
    [
        .. poll.Options.Select(option => new PollOptionBar(
            option.Text, VotesOf(poll, option), CssPercent.Of(100 * (poll.ShareOf(option) ?? 0)), option.IsChosen)),
    ];

    /// <summary>What sets the poll apart from a plain open one; empty for such a one.</summary>
    public static string KindsOf(Poll poll) => string.Join(" · ",
        new[] { (poll.IsMultipleChoice, "multiple answers"), (poll.IsQuiz, "quiz"), (poll.IsClosed, "closed") }
            .Where(kind => kind.Item1)
            .Select(kind => kind.Item2));

    private static string VotesOf(Poll poll, PollOption option)
    {
        if (option.Voters is not { } voters)
            return Placeholder.Missing;

        return poll.ShareOf(option) is { } share
            ? $"{NumberFormat.Integer(voters)} · {NumberFormat.Percent(share)}"
            : NumberFormat.Integer(voters);
    }
}
