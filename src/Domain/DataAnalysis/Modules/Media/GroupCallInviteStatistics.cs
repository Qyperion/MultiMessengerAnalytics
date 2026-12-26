using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

/// <param name="UserId">Null when the source did not tell who invited.</param>
public sealed record GroupCallInviter(string? UserId, int Invites, DateTime First, DateTime Last);

/// <summary>Invitations into a running group call, as the chat's service lines tell them.</summary>
public sealed class GroupCallInviteStatistics
{
    public int InvitesCount { get; }

    /// <summary>Most invites first.</summary>
    public IReadOnlyList<GroupCallInviter> ByInviter { get; }

    public GroupCallInviteStatistics(IReadOnlyCollection<Message> messages)
    {
        var invites = new List<(DateTime Date, string? UserId)>();
        foreach (var message in messages)
        {
            if (message.ServiceEvent is { Kind: ServiceEventKind.GroupCallInvite } invite)
                invites.Add((message.Date, invite.ActorUserId));
        }

        InvitesCount = invites.Count;
        ByInviter = invites
            .GroupBy(invite => invite.UserId)
            .Select(group => new GroupCallInviter(
                group.Key, group.Count(), group.Min(invite => invite.Date), group.Max(invite => invite.Date)))
            .OrderByDescending(inviter => inviter.Invites)
            .ThenBy(inviter => inviter.First)
            .ToList();
    }
}
