using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

internal static class GroupRosters
{
    extension(IDataProvider provider)
    {
        public Task<DtoChatRoster> GetChatRoster(string groupId, CancellationToken cancellationToken) =>
            provider.GetChatRoster(new DtoInputPeer { Id = groupId, PeerType = DtoInputPeerType.Chat }, cancellationToken);
    }
}
