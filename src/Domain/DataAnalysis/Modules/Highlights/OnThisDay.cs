using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;

/// <summary>One message, or identical short messages in a row (a roll call of "+"), which say no more than one of them.</summary>
public sealed record OnThisDayRun(Message First, int AuthorsCount);

/// <param name="FirstRuns">The day's first runs in the order they were sent, at most <see cref="OnThisDay.ShownRuns"/>.</param>
public sealed record OnThisDayYear(DateTime Day, int MessagesCount, IReadOnlyList<OnThisDayRun> FirstRuns);

/// <summary>What the chat wrote on one calendar day of the years up to the anchor day, by statistical days. Read from the
/// messages on every call and kept nowhere.</summary>
public static class OnThisDay
{
    public const int ShownRuns = 3;

    private const int MaxFoldedTextLength = 5;

    public static DateTime? LastActiveDay(IEnumerable<Message> messages, DayBoundary dayBoundary)
    {
        DateTime? last = null;
        foreach (var message in messages)
        {
            if (message.IsAuthored && (last is null || message.Date > last))
                last = message.Date;
        }

        return last is { } date ? dayBoundary.DayOf(date) : null;
    }

    /// <summary>Newest first, only days before <paramref name="anchorDay"/>: this year's day too once it has passed, never
    /// the anchor day itself. 29 February matches only the leap years.</summary>
    public static IReadOnlyList<OnThisDayYear> Before(
        IEnumerable<Message> messages, DayBoundary dayBoundary, DateTime anchorDay, int month, int day)
    {
        var byYear = new Dictionary<int, List<Message>>();
        foreach (var message in messages)
        {
            if (!message.IsAuthored)
                continue;

            var messageDay = dayBoundary.DayOf(message.Date);
            if (messageDay >= anchorDay || messageDay.Month != month || messageDay.Day != day)
                continue;

            if (!byYear.TryGetValue(messageDay.Year, out var yearMessages))
                byYear[messageDay.Year] = yearMessages = [];
            yearMessages.Add(message);
        }

        return byYear
            .OrderByDescending(entry => entry.Key)
            .Select(entry => new OnThisDayYear(
                new DateTime(entry.Key, month, day),
                entry.Value.Count,
                FirstRuns(entry.Value.InSentOrder())))
            .ToList();
    }

    private static List<OnThisDayRun> FirstRuns(IEnumerable<Message> dayMessages)
    {
        var runs = new List<(string? Key, Message First, HashSet<string> Authors)>();
        foreach (var message in dayMessages)
        {
            var key = FoldKey(message);
            if (key is not null && runs.Count > 0 && runs[^1].Key == key)
            {
                runs[^1].Authors.Add(message.FromId);
                continue;
            }

            if (runs.Count == ShownRuns)
                break;

            runs.Add((key, message, new HashSet<string>(StringComparer.Ordinal) { message.FromId }));
        }

        return runs.Select(run => new OnThisDayRun(run.First, run.Authors.Count)).ToList();
    }

    private static string? FoldKey(Message message)
    {
        if (message.Media.Type != MediaType.None || message.Call.Type != CallType.None)
            return null;

        var text = message.Text?.Trim();
        return text is { Length: > 0 and <= MaxFoldedTextLength } ? text.ToLowerInvariant() : null;
    }
}
