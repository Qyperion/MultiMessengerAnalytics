using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Roles;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

/// <summary>Consumes the wave-two <see cref="NetworkStructureStatistics"/>, so it runs after both waves.</summary>
public sealed class MemberRolesStatistics
{
    public IReadOnlyDictionary<string, IReadOnlyList<MemberRole>> RolesByUserId { get; }
        = new Dictionary<string, IReadOnlyList<MemberRole>>();

    // Declaration order is priority: a member keeps the first MaxBadgesPerMember roles that apply.
    private static readonly (MemberRole Role, bool ReadsReplies, Func<MemberSignals, bool> Applies)[] Rules =
    [
        (MemberRole.Starter, false, signals => signals.InitiativeCount >= StarterMinInitiatives && signals.MessageShare > 0
            && signals.InitiativeShare >= StarterInitiativeShareMultiplier * signals.MessageShare),
        (MemberRole.Responder, true, signals => signals.RepliesSent >= ResponderMinRepliesSent
            && signals.RepliesSent >= ResponderSentToReceivedMultiplier * signals.RepliesReceived),
        (MemberRole.Broadcaster, true, signals => signals.MonologuePercentage >= BroadcasterMinMonologuePercentage
            && signals.RepliesReceivedPerMessage <= BroadcasterMaxRepliesReceivedPerMessage),
        (MemberRole.Connector, true, signals => signals.IsConnector),
        (MemberRole.Companion, false, signals => signals.SessionShare >= CompanionMinSessionShare
            && signals.MessageShare < CompanionMaxMessageShare),
    ];

    /// <param name="tellsReplies">Without reply links "no replies" means nothing, so no role reads them.</param>
    public MemberRolesStatistics(
        IReadOnlyList<UserMessagesStatistics> usersStatistics,
        InitiativeStatistics initiatives,
        MonologueStatistics monologues,
        InteractionNetworkStatistics network,
        NetworkStructureStatistics structure,
        SessionCoAttendanceStatistics coAttendance,
        int sessionsCount,
        bool tellsReplies = true)
    {
        ArgumentNullException.ThrowIfNull(usersStatistics);
        ArgumentNullException.ThrowIfNull(initiatives);
        ArgumentNullException.ThrowIfNull(monologues);
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(structure);
        ArgumentNullException.ThrowIfNull(coAttendance);

        var members = usersStatistics.Participants().ToList();
        var roles = new Dictionary<string, IReadOnlyList<MemberRole>>(StringComparer.Ordinal);
        RolesByUserId = roles;

        if (members.Count == 0)
            return;

        long totalMessages = members.Sum(member => (long)member.CountStatistics.MessagesCount);
        int totalInitiatives = initiatives.TotalInitiatives;

        var initiativeCountById = initiatives.UsersResults
            .ToDictionary(result => result.UserId, result => result.InitiativesCount, StringComparer.Ordinal);
        var monologuePctById = monologues.UsersResults
            .ToDictionary(result => result.UserId, result => result.MonologueMessagesPercentage, StringComparer.Ordinal);
        var connectorIds = ConnectorCandidates(members, structure);

        foreach (var member in members)
        {
            var signals = SignalsOf(member);
            roles[member.MemberId] = Rules
                .Where(rule => (tellsReplies || !rule.ReadsReplies) && rule.Applies(signals))
                .Select(rule => rule.Role)
                .Take(MaxBadgesPerMember)
                .ToList();
        }

        MemberSignals SignalsOf(UserMessagesStatistics member)
        {
            var id = member.MemberId;
            int messages = member.CountStatistics.MessagesCount;
            int initiativeCount = initiativeCountById.GetValueOrDefault(id);
            int repliesReceived = network.RepliesReceivedByUserId.GetValueOrDefault(id);

            return new MemberSignals(
                MessageShare: totalMessages > 0 ? (double)messages / totalMessages : 0,
                InitiativeCount: initiativeCount,
                InitiativeShare: totalInitiatives > 0 ? (double)initiativeCount / totalInitiatives : 0,
                MonologuePercentage: monologuePctById.GetValueOrDefault(id),
                RepliesSent: network.RepliesSentByUserId.GetValueOrDefault(id),
                RepliesReceived: repliesReceived,
                RepliesReceivedPerMessage: messages > 0 ? (double)repliesReceived / messages : 0,
                IsConnector: connectorIds.Contains(id),
                SessionShare: sessionsCount > 0
                    ? (double)coAttendance.SessionsAttendedByUserId.GetValueOrDefault(id) / sessionsCount
                    : 0);
        }
    }

    private readonly record struct MemberSignals(
        double MessageShare,
        int InitiativeCount,
        double InitiativeShare,
        double MonologuePercentage,
        int RepliesSent,
        int RepliesReceived,
        double RepliesReceivedPerMessage,
        bool IsConnector,
        double SessionShare);

    // The floor keeps a group with no real bridge from minting Connectors out of near-zero float noise.
    private static HashSet<string> ConnectorCandidates(
        IReadOnlyList<UserMessagesStatistics> members, NetworkStructureStatistics structure)
    {
        int decileCount = Math.Max(1, (int)Math.Ceiling(members.Count * ConnectorTopFraction));

        return members
            .Select(member => member.MemberId)
            .OrderByDescending(id => structure.BetweennessByUserId.GetValueOrDefault(id))
            .ThenBy(id => id, StringComparer.Ordinal)
            .Take(decileCount)
            .Where(id => structure.BetweennessByUserId.GetValueOrDefault(id) >= ConnectorMinBetweenness)
            .ToHashSet(StringComparer.Ordinal);
    }
}
