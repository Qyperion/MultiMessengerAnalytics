using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.MessagesSearching.Models;

public sealed class MediaMessagesSearchOptions : MessagesSearchOptions
{
    public long? MinMediaSize { get; set; }
    public long? MaxMediaSize { get; set; }
    public IReadOnlyList<MediaType>? ContainMediaTypes { get; set; }
}
