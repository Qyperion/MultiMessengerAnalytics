using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Pages.Dialogs;

public class DialogLoadingComponent : ConversationLoadingPageBase
{
    // Route-bound: every @page template declares the segment.
    [Parameter]
    public string DialogId { get; set; } = default!;

    protected override string ConversationId => DialogId;

    // Via AllConversations, not AppState.Dialogs: a group has no DtoDialog.
    protected override ConversationDescriptor? FindConversation() => AppState.AllConversations.FirstOrDefault(x => x.Id == DialogId);

    // A private dialog's and a group's key is the raw id, known before the conversation resolves.
    protected override DialogId ResidencyKey => DialogId;

    protected override string ItemsNoun => "messages";

    protected override string LoadingNoun => "chat";

    protected override bool HasStatistics(DialogId residencyKey) => AppState.Residency.HasStatistics(residencyKey);

    protected override Task StartLoadingAsync() => Orchestrator.StartDialogLoadingAsync(AppState, DialogId);

    protected override string StatisticsUrl => AppRoutes.WithQueryOf(AppRoutes.DialogStatistics(DialogId), Navigation.Uri);

    // A chat missing from the lists has no kind to tell a private chat from a group.
    protected override IReadOnlyList<DialogListLink> ListsToLookIn { get; } = [ConversationLists.PrivateChats, ConversationLists.Groups];

    protected DtoUser? Recipient => Conversation?.Recipient;
    protected bool IsSavedMessages => Conversation is { } conversation && SavedMessages.Is(conversation, AppState.OwnerUserId);
    protected string? Title => IsSavedMessages ? AppState.Services.OwnChatName : Conversation?.DisplayTitle;
    protected bool IsGroup => Conversation?.Kind == ConversationKind.Group;

    // Live off the recipient, so a photo resolved after this page opened lands; a group's is on the descriptor.
    protected string? PhotoSrc => IsSavedMessages ? null : Recipient?.Photo?.PhotoSrc ?? Conversation?.Photo?.PhotoSrc;

    // Null: a private chat's skeleton waits for the recipient's photo.
    protected string? FallbackIcon => IsGroup ? ConversationLists.Groups.AvatarIcon : null;

    protected DialogListLink ParentList => Conversation is { } conversation
        ? ConversationLists.Of(conversation)
        : ConversationLists.PrivateChats;
}
