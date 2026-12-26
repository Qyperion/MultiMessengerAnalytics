using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

/// <param name="Turnout">Voters per participant; above 1 where people who never wrote voted. Null without results.</param>
/// <param name="Agreement">The share of the poll's voters who chose the option with the most voters, 0..1; null without
/// a vote. Where a voter may pick several options the shares of a poll add up to more than 1.</param>
/// <param name="OwnerChoices">The options the account owner voted for.</param>
public sealed record PollEntry(
    Message Message, Poll Poll, double? Turnout, double? Agreement, IReadOnlyList<PollOption> OwnerChoices);

public sealed record PollsByAuthor(string AuthorId, int Polls);

/// <summary>Polls asked in the chat with their votes as of loading; a forwarded poll is not the chat's and is left out.</summary>
public sealed class PollStatistics
{
    /// <summary>Who could vote: everyone who wrote in the chat, in a slice too. The member list would not do: it is today's,
    /// and a poll of a time when the group was larger would read above 100%.</summary>
    public int Participants { get; }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<PollEntry> Polls { get; }

    /// <summary>Most polls first.</summary>
    public IReadOnlyList<PollsByAuthor> ByAuthor { get; }

    public int PollsCount => Polls.Count;
    public bool HasPolls => Polls.Count > 0;

    public int ClosedCount { get; }
    public int QuizCount { get; }
    public int MultipleChoiceCount { get; }
    public int OwnerVotedCount { get; }

    public double? AverageTurnout { get; }
    public double? AverageAgreement { get; }

    public PollStatistics(IReadOnlyCollection<Message> messages, int participants)
    {
        Participants = participants;

        Polls = messages
            .Select(message => !message.IsForwarded && message.Media.Poll is { } poll ? Entry(message, poll, participants) : null)
            .OfType<PollEntry>()
            .OrderByDescending(entry => entry.Message.Date)
            .ToList();
        ByAuthor = Polls
            .GroupBy(entry => entry.Message.FromId, StringComparer.Ordinal)
            .Select(group => new PollsByAuthor(group.Key, group.Count()))
            .OrderByDescending(author => author.Polls)
            .ThenBy(author => author.AuthorId, StringComparer.Ordinal)
            .ToList();

        ClosedCount = Polls.Count(entry => entry.Poll.IsClosed);
        QuizCount = Polls.Count(entry => entry.Poll.IsQuiz);
        MultipleChoiceCount = Polls.Count(entry => entry.Poll.IsMultipleChoice);
        OwnerVotedCount = Polls.Count(entry => entry.OwnerChoices.Count > 0);
        AverageTurnout = AverageOf(Polls.Select(entry => entry.Turnout));
        AverageAgreement = AverageOf(Polls.Select(entry => entry.Agreement));
    }

    private static PollEntry Entry(Message message, Poll poll, int participants)
    {
        double? turnout = poll.TotalVoters is { } voters && participants > 0 ? (double)voters / participants : null;
        var leader = poll.Options.Any(option => option.Voters > 0) ? poll.Options.MaxBy(option => option.Voters ?? 0) : null;
        return new PollEntry(message, poll, turnout, poll.ShareOf(leader), [.. poll.Options.Where(option => option.IsChosen)]);
    }

    private static double? AverageOf(IEnumerable<double?> values)
    {
        var known = values.OfType<double>().ToList();
        return known.Count > 0 ? known.Average() : null;
    }
}
