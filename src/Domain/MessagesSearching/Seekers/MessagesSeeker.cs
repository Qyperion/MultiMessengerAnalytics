using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.MessagesSearching.Seekers;

public abstract class MessagesSeeker<T>(T searchOptions) : IMessagesSeeker
    where T : MessagesSearchOptions
{
    protected T SearchOptions { get; } = searchOptions;

    public abstract IReadOnlyList<MessageWithHighlightings> FilterMessages(IReadOnlyCollection<Message> allMessages);

    protected IEnumerable<Message> Prefilter(IEnumerable<Message> allMessages)
    {
        IEnumerable<Message> filteredMessages = allMessages;

        if (SearchOptions.FromUsersIds?.ToHashSet(StringComparer.Ordinal) is { Count: > 0 } fromUsersIds)
            filteredMessages = filteredMessages.Where(message => fromUsersIds.Contains(PostAttribution.Of(message).Id));

        if (SearchOptions.FirstDay is { } firstDay)
            filteredMessages = filteredMessages.Where(message => DateOnly.FromDateTime(message.Date) >= firstDay);

        if (SearchOptions.LastDay is { } lastDay)
            filteredMessages = filteredMessages.Where(message => DateOnly.FromDateTime(message.Date) <= lastDay);

        return filteredMessages;
    }

    protected static MessageWithHighlightings Unhighlighted(Message message) => new()
    {
        Message = message,
        TextSegments = [TextSegment.Plain(message.Text)],
    };

    /// <param name="measure">Null where the message has nothing to measure: such a message is within no limit.</param>
    protected static IEnumerable<Message> ApplyRangeFilter<TValue>(
        IEnumerable<Message> source,
        TValue? min,
        TValue? max,
        Func<Message, TValue?> measure)
        where TValue : struct, IComparable<TValue>
    {
        if (min is { } lowerBound)
            source = source.Where(message => measure(message) is { } value && value.CompareTo(lowerBound) >= 0);

        if (max is { } upperBound)
            source = source.Where(message => measure(message) is { } value && value.CompareTo(upperBound) <= 0);

        return source;
    }
}
