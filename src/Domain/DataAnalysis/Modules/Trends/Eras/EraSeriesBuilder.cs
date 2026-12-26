using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

internal static class EraSeriesBuilder
{
    /// <returns>Every week from the first message's to the last one's, the empty ones between them included.</returns>
    public static IReadOnlyList<EraPeriod> Build(
        DialogAnalysisContext context, IReadOnlyList<DialogSession> sessions, string? firstParticipantId)
    {
        var authored = context.Facts.Where(fact => fact.Message.IsAuthored).ToList();
        if (authored.Count == 0)
            return [];

        var first = EraWeeks.StartOf(authored[0].Message.Date);
        var last = EraWeeks.StartOf(authored[^1].Message.Date);

        var periods = new List<EraPeriod>();
        for (var start = first; start <= last; start = EraWeeks.Next(start))
            periods.Add(new EraPeriod { Start = start });

        EraPeriod PeriodOf(DateTime moment) => periods[EraWeeks.Between(first, EraWeeks.StartOf(moment))];

        foreach (var fact in authored)
        {
            var period = PeriodOf(fact.Message.Date);
            period.Messages++;
            period.Authors.Add(fact.Message.FromId);
            if (fact.Message.FromId == firstParticipantId)
                period.FirstParticipantMessages++;

            if (fact.IsText)
            {
                period.TextMessages++;
                period.TextChars += fact.TextLength;
            }
        }

        foreach (var restart in context.InitiativeEvents)
        {
            var period = PeriodOf(restart.Date);
            period.Restarts++;
            if (restart.UserId == firstParticipantId)
                period.FirstParticipantRestarts++;
        }

        foreach (var session in sessions)
        {
            foreach (var (previous, answer) in session.Answers())
                PeriodOf(answer.Date).Answers.Add((answer.Date - previous.Date).TotalMinutes);
        }

        foreach (var period in periods)
            period.ActiveMembers = period.Authors.Count;

        return periods;
    }
}

/// <summary>The weeks of <see cref="PeriodCalendar"/>: from Monday, on the clock.</summary>
internal static class EraWeeks
{
    public static DateTime StartOf(DateTime moment) => PeriodCalendar.Align(moment, PeriodGrouping.Week);

    public static DateTime Next(DateTime start) => PeriodCalendar.Next(start, PeriodGrouping.Week);

    /// <summary>The first week that begins on <paramref name="day"/> or after it.</summary>
    public static DateTime FirstWholeFrom(DateTime day) => StartOf(day) is var start && start < day.Date ? Next(start) : start;

    /// <param name="end">Exclusive.</param>
    /// <returns>The last week that ends by <paramref name="end"/>.</returns>
    public static DateTime LastWholeBefore(DateTime end) => StartOf(end).AddDays(-7);

    public static int Between(DateTime from, DateTime to) => (int)Math.Round((to - from).TotalDays / 7);
}
