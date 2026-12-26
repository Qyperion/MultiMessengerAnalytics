using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

/// <summary>Reaction edges need the opt-in reactor identities; without them every other figure is unchanged.</summary>
public sealed class InteractionNetworkStatistics
{
    /// <summary>Strongest first; of equal edges, the pair that replied first.</summary>
    public IReadOnlyList<InteractionEdge> ReplyEdges { get; } = [];
    public IReadOnlyList<InteractionEdge> MentionEdges { get; } = [];
    public IReadOnlyList<InteractionEdge> ReactionEdges { get; } = [];
    public IReadOnlyList<PairLink> ReactionPairs { get; } = [];

    public int TotalReplyInteractions { get; }

    public int TotalMentionInteractions { get; }

    public int UnresolvedMentions { get; }

    public IReadOnlyDictionary<string, int> RepliesSentByUserId { get; }
    public IReadOnlyDictionary<string, int> RepliesReceivedByUserId { get; }
    public IReadOnlyDictionary<string, int> MentionsSentByUserId { get; }
    public IReadOnlyDictionary<string, int> MentionsReceivedByUserId { get; }
    public IReadOnlyDictionary<string, int> ReactionsGivenByUserId { get; }
    public IReadOnlyDictionary<string, int> ReactionsReceivedAttributedByUserId { get; }

    public int AttributedReactions { get; }

    public int UnattributedReactions { get; }

    /// <param name="replies">Over the chronological messages.</param>
    /// <param name="entitiesAreComplete"><see cref="MessageFacts.EntitiesAreComplete"/> of every message.</param>
    internal InteractionNetworkStatistics(ReplyGraph replies, IReadOnlyCollection<User> users, bool entitiesAreComplete)
    {
        ArgumentNullException.ThrowIfNull(replies);
        ArgumentNullException.ThrowIfNull(users);

        var participantIds = users.ToAttributableUserIdSet();

        var replyTally = new EdgeTally(participantIds);
        var mentionTally = new EdgeTally(participantIds);
        var reactionTally = new EdgeTally(participantIds);

        RepliesSentByUserId = replyTally.SentBy;
        RepliesReceivedByUserId = replyTally.ReceivedBy;
        MentionsSentByUserId = mentionTally.SentBy;
        MentionsReceivedByUserId = mentionTally.ReceivedBy;
        ReactionsGivenByUserId = reactionTally.SentBy;
        ReactionsReceivedAttributedByUserId = reactionTally.ReceivedBy;

        if (replies.Messages.IsEmpty() || participantIds.Count == 0)
            return;

        CountReplies(replies, participantIds, replyTally);
        UnresolvedMentions = CountMentions(replies.Messages, participantIds, BuildUsernameIndex(users), entitiesAreComplete, mentionTally);
        int totalReactions = CountReactions(replies.Messages, participantIds, reactionTally);

        ReplyEdges = replyTally.ToEdges();
        MentionEdges = mentionTally.ToEdges();
        ReactionEdges = reactionTally.ToEdges();
        ReactionPairs = PairLink.FoldDirected(ReactionEdges);

        TotalReplyInteractions = ReplyEdges.Sum(edge => edge.Count);
        TotalMentionInteractions = MentionEdges.Sum(edge => edge.Count);
        AttributedReactions = ReactionEdges.Sum(edge => edge.Count);
        UnattributedReactions = totalReactions - AttributedReactions;
    }

    private static void CountReplies(ReplyGraph replies, IReadOnlySet<string> participantIds, EdgeTally tally)
    {
        foreach (var message in replies.Messages)
        {
            if (replies.TryGetRepliedParticipant(message, participantIds, out var repliedToId))
                tally.Add(message.FromId, repliedToId);
        }
    }

    /// <returns>The @-handles that resolved to no known user.</returns>
    private static int CountMentions(
        IReadOnlyList<Message> messages,
        IReadOnlySet<string> participantIds,
        IReadOnlyDictionary<string, string> userIdByUsername,
        bool entitiesAreComplete,
        EdgeTally tally)
    {
        int unresolved = 0;
        foreach (var message in messages)
        {
            if (!message.IsAuthored || !participantIds.Contains(message.FromId) || !message.IsTextMessage)
                continue;

            foreach (var (mentionedId, isUnresolved) in ResolveMentions(message, userIdByUsername, entitiesAreComplete))
            {
                if (isUnresolved)
                {
                    unresolved++;
                    continue;
                }
                if (string.IsNullOrEmpty(mentionedId) || !participantIds.Contains(mentionedId)
                    || mentionedId == message.FromId)
                    continue;

                tally.Add(message.FromId, mentionedId);
            }
        }

        return unresolved;
    }

    /// <returns>Every reaction on a participant's message, attributed or not, matching Influence's total.</returns>
    private static int CountReactions(IReadOnlyList<Message> messages, IReadOnlySet<string> participantIds, EdgeTally tally)
    {
        int totalReactions = 0;
        foreach (var message in messages)
        {
            if (!message.IsAuthored || !participantIds.Contains(message.FromId)
                || message.Reactions is not { Count: > 0 })
                continue;

            foreach (var reaction in message.Reactions)
            {
                totalReactions += reaction.Count;
                if (reaction.ReactorUserIds is not { Count: > 0 })
                    continue;

                foreach (var reactorId in reaction.ReactorUserIds)
                {
                    if (string.IsNullOrEmpty(reactorId) || !participantIds.Contains(reactorId)
                        || reactorId == message.FromId)
                        continue;

                    tally.Add(reactorId, message.FromId);
                }
            }
        }

        return totalReactions;
    }

    // Entities win: a MentionName carries the exact user id (works for handle-less users) and is never "unresolved";
    // only a message whose entities tell nothing of its mentions falls back to the heuristic scan.
    private static IEnumerable<(string? MentionedUserId, bool Unresolved)> ResolveMentions(
        Message message, IReadOnlyDictionary<string, string> userIdByUsername, bool entitiesAreComplete)
    {
        if (entitiesAreComplete
                ? message.Entities is { Count: > 0 }
                : message.Entities.Any(entity => entity.Type is TextEntityType.Mention or TextEntityType.MentionName))
        {
            foreach (var entity in message.Entities)
            {
                switch (entity.Type)
                {
                    case TextEntityType.MentionName when !string.IsNullOrEmpty(entity.UserId):
                        yield return (entity.UserId, false);
                        break;
                    case TextEntityType.Mention when ExtractHandle(message.Text, entity) is { } handle:
                        yield return userIdByUsername.TryGetValue(handle, out var byHandle)
                            ? (byHandle, false)
                            : (null, true);
                        break;
                }
            }
            yield break;
        }

        foreach (var handle in MentionParser.Parse(message.Text))
            yield return userIdByUsername.TryGetValue(handle, out var mentionedId)
                ? (mentionedId, false)
                : (null, true);
    }

    private static string? ExtractHandle(string? text, TextEntity entity) =>
        entity.SliceOf(text)?.TrimStart('@') is { Length: > 0 } handle ? handle : null;

    // Usernames are unique on Telegram, so last-writer-wins only matters on dirty input.
    private static Dictionary<string, string> BuildUsernameIndex(IReadOnlyCollection<User> users)
    {
        var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var user in users)
        {
            if (!string.IsNullOrEmpty(user.Id) && !string.IsNullOrWhiteSpace(user.Username))
                index[user.Username] = user.Id;
        }
        return index;
    }

    // Fed in chronological order, so of equal edges the one that came first leads.
    private sealed class EdgeTally(IReadOnlyCollection<string> participantIds)
    {
        private readonly Dictionary<(string From, string To), int> _counts = [];
        private readonly List<(string From, string To)> _firstSeen = [];

        public Dictionary<string, int> SentBy { get; } = NewCounter(participantIds);
        public Dictionary<string, int> ReceivedBy { get; } = NewCounter(participantIds);

        public void Add(string from, string to)
        {
            if (_counts.TryAdd((from, to), 1))
                _firstSeen.Add((from, to));
            else
                _counts[(from, to)]++;
            SentBy[from]++;
            ReceivedBy[to]++;
        }

        public IReadOnlyList<InteractionEdge> ToEdges() =>
            _firstSeen
                .Select(pair => new InteractionEdge(pair.From, pair.To, _counts[pair]))
                .OrderByDescending(edge => edge.Count)
                .ToList();

        private static Dictionary<string, int> NewCounter(IEnumerable<string> participantIds) =>
            participantIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
    }
}
