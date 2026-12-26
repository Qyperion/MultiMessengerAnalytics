using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

public static class ReactionRanking
{
    /// <summary>Every custom emoji folds into this one entry: each is an opaque id with no glyph to render.</summary>
    public const string CustomEmojiKey = "custom-emoji";

    extension(IEnumerable<Reaction> reactions)
    {
        public IEnumerable<ReactionCount> RankByEmoji() =>
            reactions
                .GroupBy(reaction => (reaction.IsCustomEmoji, Emoji: reaction.IsCustomEmoji ? CustomEmojiKey : reaction.Emoji))
                .Select(group => new ReactionCount
                {
                    Emoji = group.Key.Emoji,
                    Count = group.Sum(reaction => reaction.Count),
                    IsCustomEmoji = group.Key.IsCustomEmoji,
                })
                .OrderByDescending(reaction => reaction.Count)
                .ThenBy(reaction => reaction.Emoji, StringComparer.Ordinal);

        /// <summary>Unlike the ranking, every custom emoji counts as its own type.</summary>
        public int CountDistinctEmoji() =>
            reactions.Select(reaction => reaction.Emoji).Distinct(StringComparer.Ordinal).Count();
    }
}
