using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.MessagesSearching.Seekers;

public sealed class MediaMessagesSeeker(MediaMessagesSearchOptions searchOptions)
    : MessagesSeeker<MediaMessagesSearchOptions>(searchOptions)
{
    public override IReadOnlyList<MessageWithHighlightings> FilterMessages(IReadOnlyCollection<Message> allMessages)
    {
        IEnumerable<Message> filteredMessages = Prefilter(allMessages)
            .Where(message => message.Media is { Type: not MediaType.None });

        filteredMessages = ApplyRangeFilter(
            filteredMessages,
            SearchOptions.MinMediaSize,
            SearchOptions.MaxMediaSize,
            message => message.Media.Size > ByteSize.Zero ? message.Media.Size : (ByteSize?)null);

        if (SearchOptions.ContainMediaTypes is { Count: > 0 } mediaTypes)
            filteredMessages = filteredMessages.Where(message => mediaTypes.Contains(message.Media.Type));

        return filteredMessages.Select(Unhighlighted).ToList();
    }
}
