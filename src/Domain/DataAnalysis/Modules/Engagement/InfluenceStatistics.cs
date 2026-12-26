using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

/// <summary>Engagement received, not produced. Reach counts repliers and mentioners only, never reactors.</summary>
public sealed class InfluenceStatistics
{
    public IReadOnlyList<InfluenceUserResult> UsersResults { get; } = [];

    public IReadOnlyDictionary<string, InfluenceUserResult> ResultByUserId { get; }
        = new Dictionary<string, InfluenceUserResult>();

    public int TotalReceivedReactions { get; }

    public int TotalReceivedReplies { get; }

    public InfluenceStatistics(
        IReadOnlyCollection<Message> messages,
        IReadOnlyCollection<User> users,
        InteractionNetworkStatistics network)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(network);

        var participants = users
            .Where(user => !string.IsNullOrEmpty(user.Id))
            .DistinctBy(user => user.Id)
            .ToList();

        if (participants.Count == 0 || messages.IsEmpty())
            return;

        var participantIds = participants.ToAttributableUserIdSet();
        var (receivedReactions, receivedReactionsByAuthor) = SumReceivedReactions(messages, participantIds);
        var reach = CountReachPartners(network, participantIds);
        var topFansByAuthor = BuildTopFansByAuthor(network);

        UsersResults = participants
            .Select(user => new InfluenceUserResult
            {
                UserId = user.Id,
                Username = user.FullName,
                ReceivedReactions = receivedReactions.GetValueOrDefault(user.Id),
                TopReceivedReactions = TopReceivedReactionsFor(receivedReactionsByAuthor[user.Id]),
                ReceivedReplies = network.RepliesReceivedByUserId.GetValueOrDefault(user.Id),
                Reach = reach[user.Id],
                TopFans = topFansByAuthor.GetValueOrDefault(user.Id) ?? [],
            })
            .OrderByDescending(result => result.ReceivedEngagement)
            .ThenByDescending(result => result.Reach)
            .ToList();

        ResultByUserId = UsersResults.ToDictionary(result => result.UserId, StringComparer.Ordinal);
        TotalReceivedReactions = UsersResults.Sum(result => result.ReceivedReactions);
        TotalReceivedReplies = network.TotalReplyInteractions;
    }

    private static (Dictionary<string, int> Totals, Dictionary<string, List<Reaction>> Reactions) SumReceivedReactions(
        IReadOnlyCollection<Message> messages, IReadOnlySet<string> participantIds)
    {
        var totals = participantIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var reactions = participantIds.ToDictionary(id => id, _ => new List<Reaction>(), StringComparer.Ordinal);
        foreach (var message in messages)
        {
            if (!message.IsAuthored || !participantIds.Contains(message.FromId)
                || message.Reactions is not { Count: > 0 })
                continue;
            totals[message.FromId] += message.ReactionsCount;
            reactions[message.FromId].AddRange(message.Reactions);
        }
        return (totals, reactions);
    }

    private static Dictionary<string, int> CountReachPartners(InteractionNetworkStatistics network, IReadOnlySet<string> participantIds)
    {
        var inboundPartners = participantIds.ToDictionary(
            id => id, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var edge in network.ReplyEdges.Concat(network.MentionEdges))
        {
            if (inboundPartners.TryGetValue(edge.ToUserId, out var partners))
                partners.Add(edge.FromUserId);
        }
        return inboundPartners.ToDictionary(entry => entry.Key, entry => entry.Value.Count, StringComparer.Ordinal);
    }

    private static Dictionary<string, IReadOnlyList<FanCount>> BuildTopFansByAuthor(InteractionNetworkStatistics network) =>
        network.ReactionEdges
            .GroupBy(edge => edge.ToUserId, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<FanCount>)group
                    .OrderByDescending(edge => edge.Count)
                    .ThenBy(edge => edge.FromUserId, StringComparer.Ordinal)
                    .Take(StatisticsConstants.Influence.TopFansCount)
                    .Select(edge => new FanCount(edge.FromUserId, edge.Count))
                    .ToList(),
                StringComparer.Ordinal);

    private static IReadOnlyList<ReactionCount> TopReceivedReactionsFor(IReadOnlyList<Reaction> received) =>
        received
            .RankByEmoji()
            .Take(StatisticsConstants.Influence.TopReceivedReactionsCount)
            .ToList();
}
