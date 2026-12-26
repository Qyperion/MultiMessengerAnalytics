using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models.Messages;

public sealed record ConversationTarget(string MessageId, string Title, IReadOnlyList<TextSegment>? Highlight = null)
{
    private const int ReadingLeadIn = 3;
    private const int ReadingLength = 30;

    public static ConversationTarget ReadingFrom(string messageId, string title) => new(messageId, title)
    {
        Before = ReadingLeadIn,
        After = ReadingLength,
        Alignment = ScrollAlignment.Start,
    };

    public static ConversationTarget? AtRecord(IReadOnlyCollection<Message> messages, string? messageId, string heading) =>
        string.IsNullOrEmpty(messageId) ? null : new ConversationTarget(messageId, RecordTitle(messages, messageId, heading));

    public static ConversationTarget? ReadingRecord(IReadOnlyCollection<Message> messages, string? messageId, string heading) =>
        string.IsNullOrEmpty(messageId) ? null : ReadingFrom(messageId, RecordTitle(messages, messageId, heading));

    private static string RecordTitle(IReadOnlyCollection<Message> messages, string messageId, string heading) =>
        ConversationIndex.Of(messages).Find(messageId) is { } message
            ? $"{heading} · {ConversationLabels.Moment(message.Date)}"
            : heading;

    public int Before { get; init; } = ConversationWindow.DefaultBefore;

    public int After { get; init; } = ConversationWindow.DefaultAfter;

    public ScrollAlignment Alignment { get; init; } = ScrollAlignment.Center;
}
