using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.MessagesSearching.Models;

public sealed class MessageWithHighlightings
{
    public required Message Message { get; set; }
    public required IReadOnlyList<TextSegment> TextSegments { get; set; }
}
