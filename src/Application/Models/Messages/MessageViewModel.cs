using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models.Messages;

public record MessageViewModel(Message Source, string? SenderName, IReadOnlyList<TextSegment>? Highlightings = null)
{
    public DateTime Date => Source.Date;
    public Media Media => Source.Media;
    public Call Call => Source.Call;
    public int TextLength => Source.Text?.Length ?? 0;

    public string MediaTypeText => MediaTypeLabels.Singular(Media.Type);

    public string MediaText => ConversationLabels.Media(Media) ?? Placeholder.Missing;

    public IReadOnlyList<TextSegment> TextSegments =>
        Highlightings ?? [TextSegment.Plain(Source.Text)];
}
