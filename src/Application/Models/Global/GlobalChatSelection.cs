using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Kind-qualified: private-dialog and basic-group ids are separate Telegram namespaces.</summary>
public sealed record GlobalChatSelection
{
    public ConversationKind Kind { get; init; }
    public required DialogId Id { get; init; }
}
