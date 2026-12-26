using MultiMessengerAnalytics.ConversationProvider.Models.Base;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

public class MessageChunk : List<DtoMessage>
{
    public MessageChunk(IEnumerable<DtoMessage> messages)
    {
        AddRange(messages);
    }
}
