using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public static class MessageContainerMappingExtensions
{
    extension(Messages_MessagesBase messagesBase)
    {
        public DtoMessagesContainer ToDto(long currentUserId = 0)
        {
            return messagesBase switch
            {
                Messages_ChannelMessages channelMessages => ToContainer(
                    channelMessages.count, channelMessages.messages, channelMessages.users, channelMessages.chats, currentUserId),
                Messages_MessagesSlice slice => ToContainer(
                    slice.count, slice.messages, slice.users, slice.chats, currentUserId),
                Messages_Messages messages => ToContainer(
                    messages.messages.Length, messages.messages, messages.users, messages.chats, currentUserId),
                _ => new DtoMessagesContainer
                {
                    Count = 0,
                    Messages = new List<DtoMessage>()
                }
            };
        }
    }

    private static DtoMessagesContainer ToContainer(
        int count,
        MessageBase[] messages,
        Dictionary<long, User> users,
        Dictionary<long, ChatBase> chats,
        long currentUserId)
    {
        var nameResolver = new PeerNameResolver(users, chats);

        return new DtoMessagesContainer
        {
            Count = count,
            Messages = messages.Select(m => m.ToDto(currentUserId, nameResolver)).OfType<DtoMessage>().ToList()
        };
    }
}
