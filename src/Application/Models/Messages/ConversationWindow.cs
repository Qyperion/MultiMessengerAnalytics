using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models.Messages;

/// <param name="SenderChanged">Also set on a new day, after a pause or after a service line: the message opens a run.</param>
public sealed record ConversationItem(Message Message, bool IsTarget, DateOnly? NewDay, string? Pause, bool SenderChanged);

/// <param name="AuthorId">Null for a service line, which names who acted itself, and for a message that is not here.</param>
public sealed record ConversationReply(string? AuthorId, string Excerpt);

public sealed class ConversationWindow
{
    public const int DefaultBefore = 8;
    public const int DefaultAfter = 8;
    public const int Step = 20;
    public static readonly TimeSpan PauseThreshold = TimeSpan.FromHours(1);

    private readonly ConversationSource _source;
    private readonly ConversationIndex _index;

    private ConversationWindow(ConversationSource source, ConversationIndex index, string targetMessageId, int before, int after)
    {
        _source = source;
        _index = index;
        TargetMessageId = targetMessageId;
        Before = before;
        After = after;

        if (index.PositionOf(targetMessageId) is not { } target)
        {
            Items = [];
            Days = [];
            return;
        }

        int first = Math.Max(0, target - before);
        int last = Math.Min(index.Count - 1, target + after);
        HasEarlier = first > 0;
        HasLater = last < index.Count - 1;
        Items = BuildItems(first, last, target);
        Days = DaysOf(Items);
    }

    public static ConversationWindow Around(
        ConversationSource source, string targetMessageId, int before = DefaultBefore, int after = DefaultAfter) =>
        new(source, ConversationIndex.Of(source.Messages), targetMessageId, before, after);

    public string TargetMessageId { get; }

    public int Before { get; }

    public int After { get; }

    public IReadOnlyList<ConversationItem> Items { get; }

    /// <summary>The items cut where a day begins, so that a day's label stays over its own messages alone.</summary>
    public IReadOnlyList<IReadOnlyList<ConversationItem>> Days { get; }

    public bool IsEmpty => Items.Count == 0;

    public bool HasEarlier { get; }

    public bool HasLater { get; }

    public string StartCaption => _source.WithinPeriod ? "Start of the period" : "Start of the conversation";

    public string EndCaption => _source.WithinPeriod ? "End of the period" : "Latest loaded message";

    public ConversationWindow WithEarlier() => new(_source, _index, TargetMessageId, Before + Step, After);

    public ConversationWindow WithLater() => new(_source, _index, TargetMessageId, Before, After + Step);

    public ConversationReply? ReplyOf(Message message)
    {
        if (string.IsNullOrEmpty(message.ReplyToMessageId))
            return null;

        if (_index.Find(message.ReplyToMessageId) is not { } replied)
            return new ConversationReply(null, _source.WithinPeriod ? "message outside the period" : "message outside the loaded history");

        return ConversationLabels.IsServiceLine(replied)
            ? new ConversationReply(null, ConversationLabels.ServiceLine(replied, _source.Names))
            : new ConversationReply(replied.FromId, ConversationLabels.Excerpt(replied, _source.KnownData));
    }

    private static List<IReadOnlyList<ConversationItem>> DaysOf(IReadOnlyList<ConversationItem> items)
    {
        var days = new List<IReadOnlyList<ConversationItem>>();
        List<ConversationItem>? day = null;
        foreach (var item in items)
        {
            if (day is null || item.NewDay is not null)
            {
                day = [];
                days.Add(day);
            }

            day.Add(item);
        }
        return days;
    }

    private List<ConversationItem> BuildItems(int first, int last, int target)
    {
        var items = new List<ConversationItem>(last - first + 1);
        Message? previous = null;
        for (int position = first; position <= last; position++)
        {
            var message = _index[position];
            var day = DateOnly.FromDateTime(message.Date);
            DateOnly? newDay = previous is null || DateOnly.FromDateTime(previous.Date) != day ? day : null;

            var sincePrevious = previous is null ? TimeSpan.Zero : message.Date - previous.Date;
            string? pause = sincePrevious >= PauseThreshold ? $"{DurationFormat.FromSeconds(sincePrevious.TotalSeconds)} later" : null;

            bool senderChanged = previous is null || ConversationLabels.IsServiceLine(previous) || previous.FromId != message.FromId
                || newDay is not null || pause is not null;
            items.Add(new ConversationItem(message, position == target, newDay, pause, senderChanged));
            previous = message;
        }
        return items;
    }
}
