using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

/// <summary>The reactions each person gave, as far as the source names who reacted: a reaction may list fewer reactors
/// than its count, or none (<see cref="Reaction.ReactorUserIds"/>). A reaction on one's own message is given to no one,
/// as the interaction network has it.</summary>
public sealed class GivenReactionStatistics
{
    private readonly Dictionary<string, ReactionsGiven> _byReactor = new(StringComparer.Ordinal);

    /// <summary>Every reaction with a known reactor on someone else's message.</summary>
    public ReactionsGiven All { get; } = new();

    public int TotalReactions { get; }

    /// <summary>Own reactions included.</summary>
    public int ReactionsWithKnownReactor { get; }

    /// <returns>0..1: the reactions with a known reactor, of all; 0 without a reaction.</returns>
    public double Coverage => TotalReactions > 0 ? (double)ReactionsWithKnownReactor / TotalReactions : 0;

    public GivenReactionStatistics(IEnumerable<Message> messages)
    {
        foreach (var message in messages)
        {
            if (message.Reactions is not { Count: > 0 } reactions)
                continue;

            foreach (var reaction in reactions)
            {
                TotalReactions += reaction.Count;
                ReactionsWithKnownReactor += reaction.ReactorUserIds.Count;
                var kind = ReactionKinds.Of(reaction);
                foreach (var reactorId in reaction.ReactorUserIds)
                {
                    if (string.Equals(reactorId, message.FromId, StringComparison.Ordinal))
                        continue;
                    if (!_byReactor.TryGetValue(reactorId, out var given))
                        _byReactor.Add(reactorId, given = new ReactionsGiven());
                    given.Add(reaction, kind);
                    All.Add(reaction, kind);
                }
            }
        }
    }

    public ReactionsGiven Of(string userId) => _byReactor.GetValueOrDefault(userId) ?? ReactionsGiven.None;
}

public sealed class ReactionsGiven
{
    private readonly Dictionary<(bool IsCustomEmoji, string Emoji), int> _byEmoji = [];

    public static ReactionsGiven None { get; } = new();

    public ReactionKindCounts Kinds { get; } = new();

    public int Total => Kinds.Total;

    /// <summary>Custom emoji fold into one entry, as in <see cref="ReactionRanking.RankByEmoji"/>.</summary>
    public IReadOnlyList<ReactionCount> MostGiven(int count) => _byEmoji
        .Select(entry => new ReactionCount { Emoji = entry.Key.Emoji, Count = entry.Value, IsCustomEmoji = entry.Key.IsCustomEmoji })
        .OrderByDescending(reaction => reaction.Count)
        .ThenBy(reaction => reaction.Emoji, StringComparer.Ordinal)
        .Take(count)
        .ToList();

    internal void Add(Reaction reaction, ReactionKind kind)
    {
        Kinds.Add(kind, 1);
        var key = (reaction.IsCustomEmoji, reaction.IsCustomEmoji ? ReactionRanking.CustomEmojiKey : reaction.Emoji);
        _byEmoji[key] = _byEmoji.GetValueOrDefault(key) + 1;
    }
}
