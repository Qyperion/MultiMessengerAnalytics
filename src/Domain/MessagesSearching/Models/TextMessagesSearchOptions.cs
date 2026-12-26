using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.MessagesSearching.Models;

public sealed class TextMessagesSearchOptions : MessagesSearchOptions
{
    public string? Text { get; set; }
    public bool UseRegularExpressions { get; set; }
    public bool IgnoreCase { get; set; }
    public bool WholeWords { get; set; }
    public int? MinMessageLength { get; set; }
    public int? MaxMessageLength { get; set; }
    public IReadOnlyList<MediaType>? ContainMediaTypes { get; set; }
}
