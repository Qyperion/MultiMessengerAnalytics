using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>Where the provider can read a message's sticker or media from.</summary>
/// <param name="MessageId">A message of the conversation that holds it.</param>
public sealed record MessagePlace(ConversationKind Kind, string ConversationId, string MessageId);
