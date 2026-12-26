namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

public static class ReactorAttribution
{
    /// <summary>Shared by the <c>recent_reactions</c> harvest and the <c>getMessageReactionsList</c> fetch: the
    /// harvest's completeness check depends on both attributing identically.</summary>
    public static void Assign(IEnumerable<DtoReaction> reactions, IReadOnlyList<DtoMessageReactor> reactors)
    {
        foreach (var reaction in reactions)
        {
            reaction.ReactorUserIds = reactors
                .Where(reactor => reactor.IsCustomEmoji == reaction.IsCustomEmoji
                    && string.Equals(reactor.Emoji, reaction.Emoji, StringComparison.Ordinal))
                .Select(reactor => reactor.UserId)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }
    }
}
