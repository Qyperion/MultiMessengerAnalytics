using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

using System.ComponentModel.DataAnnotations;

namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

public class TextSearchOptions : BaseSearchOptions
{
    [StringLength(300)]
    public string Text { get; set; } = string.Empty;

    public bool UseRegularExpressions { get; set; } = false;
    public bool IgnoreCase { get; set; } = true;
    public bool WholeWords { get; set; } = false;

    public int? MinMessageLength { get; set; }
    public int? MaxMessageLength { get; set; }

    public IReadOnlyList<MediaType> ContainMediaTypes { get; set; } = [];

    public TextMessagesSearchOptions ToTextMessagesSearchOptions()
    {
        var textMessagesSearchOptions = ToDomainOptions<TextMessagesSearchOptions>();
        textMessagesSearchOptions.Text = string.IsNullOrWhiteSpace(Text) ? null : Text;
        textMessagesSearchOptions.UseRegularExpressions = UseRegularExpressions;
        textMessagesSearchOptions.IgnoreCase = IgnoreCase;
        textMessagesSearchOptions.WholeWords = WholeWords;
        textMessagesSearchOptions.MinMessageLength = MinMessageLength;
        textMessagesSearchOptions.MaxMessageLength = MaxMessageLength;
        textMessagesSearchOptions.ContainMediaTypes = ContainMediaTypes;

        return textMessagesSearchOptions;
    }
}
