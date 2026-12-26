using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class BatchChannelScoutingStep : ConversationScoutingStep<DtoChannel>
{
    protected override ConversationKind Kind => ConversationKind.Channel;

    protected override DtoChannel[] Conversations => AppState.Channels;

    protected override ISet<DialogId> LoadedPhotoIds => AppState.LoadedChannelPhotoIds;

    protected override ISet<DialogId> FailedPhotoIds => AppState.FailedChannelPhotoIds;

    protected override DialogId IdOf(DtoChannel channel) => channel.Id;

    protected override DtoInputPeer InputPeerOf(DtoChannel channel) =>
        new() { Id = channel.Id, PeerType = DtoInputPeerType.Channel, AccessHash = channel.AccessHash };

    protected override ScoutedPhoto PhotoOf(DtoChannel channel) =>
        new(channel.Id, (provider, token) => provider.GetChannelPhoto(channel, token), photoSrc => channel.SetPhoto(photoSrc, overwriteIfExists: true));

    protected override void SetScouting(bool isScouting) => AppState.IsChannelScouting = isScouting;
}
