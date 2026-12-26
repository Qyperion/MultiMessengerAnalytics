using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

public sealed class ReactionStatistics
{
    public int TotalReactions { get; private set; }

    public int MessagesWithReactions { get; private set; }

    public int TotalMessages { get; private set; }

    public double MessagesWithReactionsPercentage { get; private set; }

    /// <summary>Per reacted message; null without one.</summary>
    public double? AverageReactionsPerMessage { get; private set; }

    public int MaxReactionsOnMessage { get; private set; }

    /// <summary>False when no message carries more than one reaction: the reactions then count the reacted messages,
    /// and every mean per reacted message is 1.</summary>
    public bool HasMessagesWithSeveralReactions => MaxReactionsOnMessage > 1;

    public int UniqueReactionTypes { get; private set; }

    public IReadOnlyList<ReactionCount> TopReactions { get; private set; } = [];

    public int CustomEmojiReactions { get; private set; }

    public int StandardEmojiReactions { get; private set; }

    /// <summary>Null without a reaction.</summary>
    public double? CustomEmojiPercentage { get; private set; }

    public IReadOnlyList<ReactionsByMessageType> ReactionsByType { get; private set; } = [];

    public ReactionKindCounts ReceivedByKind { get; } = new();

    /// <summary>Oldest first; only the years with a reaction.</summary>
    public IReadOnlyList<YearReactionKinds> ReceivedByYear { get; private set; } = [];

    public ReactionStatistics(MessagesCache cache)
    {
        CalculateStats(cache.AllMessages);
    }

    private void CalculateStats(IReadOnlyCollection<Message> messages)
    {
        TotalMessages = messages.Count;

        var tallies = new Dictionary<MediaType, TypeTally>();
        var reactions = new List<Reaction>();
        var byYear = new SortedDictionary<int, ReactionKindCounts>();
        foreach (var message in messages)
        {
            var type = message.Media.Type;
            if (!tallies.TryGetValue(type, out var tally))
                tallies.Add(type, tally = new TypeTally());
            tally.MessagesCount++;

            if (message.Reactions is not { Count: > 0 })
                continue;

            tally.MessagesWithReactionsCount++;
            tally.Reactions.AddRange(message.Reactions);
            reactions.AddRange(message.Reactions);
            if (!byYear.TryGetValue(message.Date.Year, out var year))
                byYear.Add(message.Date.Year, year = new ReactionKindCounts());
            foreach (var reaction in message.Reactions)
            {
                var kind = ReactionKinds.Of(reaction);
                ReceivedByKind.Add(kind, reaction.Count);
                year.Add(kind, reaction.Count);
            }
            MessagesWithReactions++;
            MaxReactionsOnMessage = Math.Max(MaxReactionsOnMessage, message.ReactionsCount);
        }

        ReceivedByYear = [.. byYear.Select(entry => new YearReactionKinds(entry.Key, entry.Value))];
        MessagesWithReactionsPercentage = PercentageShares.Of(MessagesWithReactions, TotalMessages);

        ReactionsByType = tallies
            .Select(entry => BuildPerType(entry.Key, entry.Value))
            .OrderByDescending(x => x.TotalReactions)
            .ToList();

        if (MessagesWithReactions == 0)
            return;

        TotalReactions = reactions.Sum(r => r.Count);

        AverageReactionsPerMessage = (double)TotalReactions / MessagesWithReactions;

        var reactionGroups = reactions.RankByEmoji().ToList();

        UniqueReactionTypes = reactions.CountDistinctEmoji();
        TopReactions = reactionGroups.Take(StatisticsConstants.Reactions.TopReactionsCount).ToList();

        CustomEmojiReactions = reactionGroups
            .Where(r => r.IsCustomEmoji)
            .Sum(r => r.Count);

        StandardEmojiReactions = TotalReactions - CustomEmojiReactions;

        CustomEmojiPercentage = PercentageShares.Of(CustomEmojiReactions, TotalReactions);
    }

    private static ReactionsByMessageType BuildPerType(MediaType type, TypeTally tally)
    {
        int totalReactions = tally.Reactions.Sum(r => r.Count);

        var topReactions = tally.Reactions
            .RankByEmoji()
            .Take(StatisticsConstants.Reactions.TopReactionsPerTypeCount)
            .ToList();

        return new ReactionsByMessageType
        {
            MessageType = type,
            MessagesCount = tally.MessagesCount,
            MessagesWithReactionsPercentage = PercentageShares.Of(tally.MessagesWithReactionsCount, tally.MessagesCount),
            TotalReactions = totalReactions,
            AverageReactionsPerMessage = tally.MessagesWithReactionsCount > 0
                ? (double)totalReactions / tally.MessagesWithReactionsCount
                : 0,
            TopReactions = topReactions,
        };
    }

    private sealed class TypeTally
    {
        public int MessagesCount { get; set; }
        public int MessagesWithReactionsCount { get; set; }
        public List<Reaction> Reactions { get; } = [];
    }
}

public sealed record YearReactionKinds(int Year, ReactionKindCounts Counts);

public sealed class ReactionCount
{
    public string Emoji { get; init; } = string.Empty;
    public int Count { get; init; }
    public bool IsCustomEmoji { get; init; }
}
