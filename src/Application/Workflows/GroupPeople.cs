using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>Carried by the run that asked for them, never through the circuit's state: a chat's load and the Global run may
/// read the same group at once.</summary>
/// <param name="Roster">Empty for a chat that is no group.</param>
/// <param name="OutsideRoster">The people the group's messages show and its roster lacks, as the provider named them; empty
/// when it named none or was not asked.</param>
public sealed record GroupPeople(DtoChatRoster Roster, IReadOnlyCollection<DtoUser> OutsideRoster)
{
    public static GroupPeople None { get; } = new(new DtoChatRoster(), []);
}
