using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.MessagesSearching.Seekers;

public interface IMessagesSeeker
{
    IReadOnlyList<MessageWithHighlightings> FilterMessages(IReadOnlyCollection<Message> allMessages);
}
