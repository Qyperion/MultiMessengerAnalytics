using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

public static class ExportReactions
{
    /// <summary>An export lists a message's reactions one by one; they are counted by emoji, in the order each emoji first
    /// comes, each naming who left it once. A reaction with no emoji is none.</summary>
    /// <param name="reactorIdOf">Asked only for a reaction that is kept.</param>
    public static IReadOnlyList<DtoReaction> Grouped<TReaction>(
        IEnumerable<TReaction> reactions, Func<TReaction, string> emojiOf, Func<TReaction, string> reactorIdOf) =>
    [
        .. reactions
            .GroupBy(reaction => ReactionEmoji.Normalized(emojiOf(reaction)), StringComparer.Ordinal)
            .Where(group => group.Key.Length > 0)
            .Select(group => new DtoReaction
            {
                Emoji = group.Key,
                Count = group.Count(),
                ReactorUserIds = [.. group.Select(reactorIdOf).Distinct(StringComparer.Ordinal)],
            }),
    ];
}
