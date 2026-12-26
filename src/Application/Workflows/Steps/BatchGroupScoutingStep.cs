using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class BatchGroupScoutingStep : ConversationScoutingStep<DtoChat>
{
    protected override ConversationKind Kind => ConversationKind.Group;

    protected override DtoChat[] Conversations => AppState.Chats;

    protected override ISet<DialogId> LoadedPhotoIds => AppState.LoadedGroupPhotoIds;

    protected override ISet<DialogId> FailedPhotoIds => AppState.FailedGroupPhotoIds;

    protected override DialogId IdOf(DtoChat chat) => chat.Id;

    protected override DtoInputPeer InputPeerOf(DtoChat chat) => chat.InputPeer;

    protected override ScoutedPhoto PhotoOf(DtoChat chat) =>
        new(chat.Id, (provider, token) => provider.GetChatPhoto(chat, token), photoSrc => chat.SetPhoto(photoSrc, overwriteIfExists: true));

    protected override void SetScouting(bool isScouting) => AppState.IsGroupScouting = isScouting;
}
