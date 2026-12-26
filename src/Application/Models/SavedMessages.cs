using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>The chat with oneself: a private dialog's id is its partner's user id, here the owner's. The messenger
/// names it (<see cref="ProviderProfile.OwnChatName"/>).</summary>
public static class SavedMessages
{
    public static bool Is(string? privateDialogId, string? ownerUserId) =>
        !string.IsNullOrEmpty(ownerUserId) && privateDialogId == ownerUserId;

    public static bool Is(DtoDialog dialog, string? ownerUserId) => Is(dialog.Id?.Id, ownerUserId);

    public static bool Is(ConversationDescriptor conversation, string? ownerUserId) =>
        conversation.Kind == ConversationKind.Private && Is(conversation.Id?.Id, ownerUserId);

    public static bool Is(DialogAnalysisResult statistics, string? ownerUserId) =>
        statistics.DialogKind == DialogKind.Private && Is(statistics.TargetDialogId, ownerUserId);
}
