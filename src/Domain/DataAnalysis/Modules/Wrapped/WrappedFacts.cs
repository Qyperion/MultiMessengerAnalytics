using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Wrapped;

/// <summary>What a Year Wrapped tells of its year's slice and no tab counts. A night message is written past midnight and
/// before the statistics day starts, so it still belongs to the evening before; a day set to start after
/// <see cref="StatisticsConstants.Wrapped.NightEndHour"/> does not make its morning a night.</summary>
public sealed class WrappedFacts
{
    private const int MonthsInYear = 12;

    private readonly IReadOnlyList<Message> _messages;
    private readonly DayBoundary _dayBoundary;
    private readonly IReadOnlyList<DialogSession> _sessions;
    private readonly ILookup<string, Message> _messagesByAuthor;
    private readonly Dictionary<string, int> _nightMessagesByAuthor;

    public WrappedFacts(DialogAnalysisResult slice)
    {
        ArgumentNullException.ThrowIfNull(slice);

        var dayBoundary = slice.Configuration.DayBoundary;
        _messages = [.. slice.AuthoredMessages];
        _dayBoundary = dayBoundary;
        _sessions = slice.SessionStatistics.Sessions;
        _messagesByAuthor = _messages.ToLookup(message => message.FromId, StringComparer.Ordinal);

        int nightEndHour = Math.Min(dayBoundary.StartHour, StatisticsConstants.Wrapped.NightEndHour);
        NightEnd = TimeSpan.FromHours(nightEndHour);
        var nightMessages = _messagesByAuthor
            .SelectMany(author => author)
            .Where(message => message.Date.Hour < nightEndHour)
            .ToList();
        _nightMessagesByAuthor = nightMessages
            .CountBy(message => message.FromId, StringComparer.Ordinal)
            .ToDictionary(StringComparer.Ordinal);

        LateNights = LateNightsOf(nightMessages, dayBoundary);
        PhotoDay = PhotoDayOf(_messages, dayBoundary);
        Days = DaysOf(_messages, dayBoundary);
    }

    public LateNights? LateNights { get; }

    /// <summary>The time of day the night messages stop at.</summary>
    public TimeSpan NightEnd { get; }

    /// <summary>The day with the most photos; of equal days, the earlier.</summary>
    public PhotoDay? PhotoDay { get; }

    /// <summary>Every day of the slice someone wrote on, oldest first.</summary>
    public IReadOnlyList<CalendarDay> Days { get; }

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<CalendarDay> DaysOf(string authorId) => DaysOf(_messagesByAuthor[authorId], _dayBoundary);

    /// <inheritdoc cref="MonthlyCounts"/>
    public int[] MonthlyMessages(int year) => MonthlyCounts(_messages, year);

    /// <inheritdoc cref="MonthlyCounts"/>
    public int[] MonthlyMessagesOf(string authorId, int year) => MonthlyCounts(_messagesByAuthor[authorId], year);

    /// <summary>A year's messages by the month of the clock, January first. New Year's night before the day starts
    /// belongs to the old year's days but to the new year's clock, so it counts in no month of either.</summary>
    public static int[] MonthlyCounts(IEnumerable<Message> messages, int year)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var months = new int[MonthsInYear];
        foreach (var message in messages)
        {
            if (message.Date.Year == year)
                months[message.Date.Month - 1]++;
        }

        return months;
    }

    public int SessionsWith(string authorId) =>
        _sessions.Count(session => session.Messages.Any(message => message.FromId == authorId));

    public int NightMessagesOf(string authorId) => _nightMessagesByAuthor.GetValueOrDefault(authorId);

    /// <summary>The reactions on the author's messages without the author's own: in a private chat, the other side's.
    /// A copy, not a change in place, as other statistics count from the message's own reactions.</summary>
    public IReadOnlyList<Reaction> ReactionsByOthersOn(string authorId) =>
        _messagesByAuthor[authorId]
            .SelectMany(message => message.Reactions)
            .Select(reaction => reaction.ReactorUserIds.Contains(authorId, StringComparer.Ordinal)
                ? new Reaction { Emoji = reaction.Emoji, IsCustomEmoji = reaction.IsCustomEmoji, Count = reaction.Count - 1 }
                : reaction)
            .Where(reaction => reaction.Count > 0)
            .ToList();

    private static LateNights? LateNightsOf(IReadOnlyList<Message> nightMessages, DayBoundary dayBoundary)
    {
        if (nightMessages.Count == 0)
            return null;

        var nights = nightMessages
            .GroupBy(message => dayBoundary.DayOf(message.Date))
            .Select(night => new LateNight(night.Key, night.InSentOrder().ToList()))
            .OrderByDescending(night => night.Messages.Count)
            .ThenBy(night => night.Day)
            .ToList();
        var latest = nightMessages
            .OrderByDescending(message => message.Date.TimeOfDay)
            .ThenBy(message => message.Date)
            .First();

        return new LateNights(
            nightMessages.Count,
            latest,
            nights.Take(StatisticsConstants.Wrapped.MaxNightRows).OrderBy(night => night.Day).ToList());
    }

    private static PhotoDay? PhotoDayOf(IEnumerable<Message> messages, DayBoundary dayBoundary)
    {
        var photoDay = messages
            .Where(message => message.Media.Type == MediaType.Photo)
            .InSentOrder()
            .GroupBy(message => dayBoundary.DayOf(message.Date))
            .OrderByDescending(day => day.Count())
            .ThenBy(day => day.Key)
            .FirstOrDefault();
        return photoDay is null ? null : new PhotoDay(photoDay.Key, [.. photoDay]);
    }

    private static List<CalendarDay> DaysOf(IEnumerable<Message> messages, DayBoundary dayBoundary) => messages
        .InSentOrder()
        .GroupBy(message => dayBoundary.DayOf(message.Date))
        .Select(day => new CalendarDay(day.Key, day.Count(), day.First().MessageId))
        .ToList();
}

public sealed record CalendarDay(DateTime Day, int MessagesCount, string FirstMessageId);

/// <param name="Messages">Chronological.</param>
public sealed record LateNight(DateTime Day, IReadOnlyList<Message> Messages);

/// <param name="Latest">The latest by the clock; of equal times, the earlier night.</param>
/// <param name="BusiestNights">The nights with the most messages, in the order of their days.</param>
public sealed record LateNights(int MessagesCount, Message Latest, IReadOnlyList<LateNight> BusiestNights);

/// <param name="Photos">Chronological.</param>
public sealed record PhotoDay(DateTime Day, IReadOnlyList<Message> Photos);
