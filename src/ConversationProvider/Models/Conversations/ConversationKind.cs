namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

/// <summary>A broadcast <see cref="Channel"/> is not an N=1 dialog: it deliberately never maps to a
/// <c>DialogKind</c>.</summary>
public enum ConversationKind
{
    Private,
    Group,
    Channel,
}
