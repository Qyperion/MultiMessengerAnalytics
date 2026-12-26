using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Month">The first day of the month.</param>
public readonly record struct MonthMessages(DateOnly Month, int Messages);

/// <summary>Built over the whole history. Periods and the timeline's months both count DayBoundary days, and messages as
/// the analysis does (<see cref="Message.IsAuthored"/>), so a month's bar holds what its slice shows.</summary>
public sealed class PeriodAvailability
{
    // Prefix sums: _messagesBefore[i] counts the messages of the days before _daysWithMessages[i].
    private readonly DateOnly[] _daysWithMessages;
    private readonly int[] _messagesBefore;
    private readonly DateOnly _today;

    private PeriodAvailability(
        DateOnly[] daysWithMessages, int[] messagesBefore, DateOnly today, IReadOnlyList<MonthMessages> months)
    {
        _daysWithMessages = daysWithMessages;
        _messagesBefore = messagesBefore;
        _today = today;
        LastMessageDay = daysWithMessages.Length > 0 ? daysWithMessages[^1] : null;
        Months = months;

        var yearsNewestFirst = daysWithMessages
            .Select(day => day.Year)
            .Distinct()
            .OrderDescending()
            .Select(AnalysisPeriod.OfYear);
        Presets = [AnalysisPeriod.AllTime, AnalysisPeriod.LastTwelveMonths, AnalysisPeriod.LastThreeMonths, .. yearsNewestFirst];
    }

    public IReadOnlyList<AnalysisPeriod> Presets { get; }

    public DateOnly? LastMessageDay { get; }

    public int MessagesCount => _messagesBefore[^1];

    public IReadOnlyList<MonthMessages> Months { get; }

    /// <param name="today">The statistics day running now.</param>
    public static PeriodAvailability Of(IReadOnlyCollection<Message> messages, DateOnly today, DayBoundary dayBoundary)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var messagesByDay = messages
            .Where(message => message.IsAuthored)
            .GroupBy(message => DateOnly.FromDateTime(dayBoundary.DayOf(message.Date)))
            .Select(day => (Day: day.Key, Messages: day.Count()))
            .OrderBy(day => day.Day)
            .ToArray();

        var messagesBefore = new int[messagesByDay.Length + 1];
        for (var index = 0; index < messagesByDay.Length; index++)
            messagesBefore[index + 1] = messagesBefore[index] + messagesByDay[index].Messages;

        return new PeriodAvailability(
            [.. messagesByDay.Select(day => day.Day)], messagesBefore, today, MonthsUpTo(today, messagesByDay));
    }

    private static List<MonthMessages> MonthsUpTo(DateOnly today, (DateOnly Day, int Messages)[] messagesByDay)
    {
        if (messagesByDay.Length == 0)
            return [];

        var messagesByMonth = messagesByDay
            .GroupBy(day => day.Day.StartOfMonth())
            .ToDictionary(month => month.Key, month => month.Sum(day => day.Messages));

        var lastMonth = messagesByMonth.Keys.Max();
        if (today.StartOfMonth() > lastMonth && !LongSilence.Follows(messagesByDay[^1].Day, today))
            lastMonth = today.StartOfMonth();

        var months = new List<MonthMessages>();
        for (var month = messagesByMonth.Keys.Min(); month <= lastMonth; month = month.AddMonths(1))
            months.Add(new MonthMessages(month, messagesByMonth.GetValueOrDefault(month)));
        return months;
    }

    public bool HasMessages(AnalysisPeriod period) => MessagesIn(period) > 0;

    public int MessagesIn(AnalysisPeriod period)
    {
        ArgumentNullException.ThrowIfNull(period);

        return period.Bounds(_today) is { } bounds
            ? _messagesBefore[FirstDayFrom(bounds.To)] - _messagesBefore[FirstDayFrom(bounds.From)]
            : MessagesCount;
    }

    private int FirstDayFrom(DateTime day)
    {
        var index = Array.BinarySearch(_daysWithMessages, DateOnly.FromDateTime(day));
        return index < 0 ? ~index : index;
    }
}
