using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class TrendSummariesBuilder
{
    public static IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<TrendSeries>> Build(
        List<MessageMetrics> authoredFacts, IReadOnlyList<string> participantOrder, IReadOnlyDictionary<string, string> userIdToName,
        TrendDateRange range, DayBoundary dayBoundary)
    {
        var rankById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < participantOrder.Count; index++)
            rankById.TryAdd(participantOrder[index], index);

        // OrderBy is stable, so the unnamed authors keep their first-message order behind the named ones.
        var authors = authoredFacts
            .GroupBy(f => f.Message.FromId)
            .OrderBy(group => rankById.GetValueOrDefault(group.Key, int.MaxValue))
            .Select(group => new AuthorFacts(
                group.Key, userIdToName.GetValueOrDefault(group.Key, User.DeletedAccountName), group.ToList()))
            .ToList();

        return TrendGroupings.BuildAll(grouping => BuildForGrouping(authoredFacts, authors, range, grouping, dayBoundary));
    }

    private readonly record struct AuthorFacts(string UserId, string Name, List<MessageMetrics> Facts);

    private static IReadOnlyList<TrendSeries> BuildForGrouping(
        List<MessageMetrics> allFacts, List<AuthorFacts> authors,
        TrendDateRange range, TrendPeriodGrouping grouping, DayBoundary dayBoundary)
    {
        var period = TrendPeriods.ToPeriod(grouping);
        var starts = PeriodCalendar.EnumerateStarts(range.First, range.Last, period);

        var series = new List<TrendSeries>
        {
            BuildSeries(ChartStatistics.AllSeriesName, userId: null, allFacts, starts, grouping, dayBoundary),
        };

        foreach (var author in authors)
            series.Add(BuildSeries(author.Name, author.UserId, author.Facts, starts, grouping, dayBoundary));

        return series;
    }

    private static TrendSeries BuildSeries(
        string seriesName, string? userId, IReadOnlyList<MessageMetrics> seriesFacts,
        IReadOnlyList<DateTime> starts, TrendPeriodGrouping grouping, DayBoundary dayBoundary)
    {
        var points = PeriodBucketer.Aggregate(
            starts, TrendPeriods.ToPeriod(grouping), seriesFacts,
            fact => fact.Message.Date,
            () => new SummaryAccumulator(dayBoundary),
            (acc, fact) => acc.Add(fact),
            (acc, start) => acc.ToPoint(start));

        return new TrendSeries(seriesName, userId, points);
    }

    // A period's messages follow the clock while its active days follow the day boundary: a message at 01:00 on the 1st is
    // the new month's, its day the old one's, so no month has more active days than days.
    private sealed class SummaryAccumulator(DayBoundary dayBoundary)
    {
        private int _messages;
        private int _textMessages;
        private long _chars;
        private int _emojis;
        private int _micro;
        private int _long;
        private int _questions;
        private int _monologueMessages;
        private int _messagesWithReactions;
        private long _reactionsTotal;
        private readonly List<string[]> _messageWords = [];
        private readonly HashSet<DateTime> _activeDays = [];

        public void Add(MessageMetrics fact)
        {
            _messages++;
            _reactionsTotal += fact.ReactionsCount;
            _activeDays.Add(dayBoundary.DayOf(fact.Message.Date));
            if (fact.HasReactions)
                _messagesWithReactions++;
            if (fact.IsInMonologue)
                _monologueMessages++;

            if (!fact.IsText)
                return;

            _textMessages++;
            _chars += fact.TextLength;
            _emojis += fact.EmojisWithoutLinks.Length;
            if (fact.IsMicro)
                _micro++;
            if (fact.IsLong)
                _long++;
            if (fact.IsQuestion)
                _questions++;
            if (fact.Words.Length > 0)
                _messageWords.Add(fact.Words);
        }

        public TrendPoint ToPoint(DateTime periodStart)
        {
            bool hasMessages = _messages > 0;
            bool hasText = _textMessages > 0;
            return new TrendPoint
            {
                PeriodStart = periodStart,
                MessagesCount = _messages,
                TextMessagesCount = _textMessages,
                MeanMessageLength = hasText ? (double)_chars / _textMessages : null,
                MicroSharePercent = hasText ? PercentageShares.Of(_micro, _textMessages) : null,
                LongSharePercent = hasText ? PercentageShares.Of(_long, _textMessages) : null,
                VocabularyRichness = MovingTypeTokenRatio.Of(_messageWords, StatisticsConstants.Vocabulary.RichnessWindowWords),
                MeanEmojiPerMessage = hasText ? (double)_emojis / _textMessages : null,
                MeanReactionsPerMessage = hasMessages ? (double)_reactionsTotal / _messages : null,
                ReactionCoveragePercent = hasMessages ? PercentageShares.Of(_messagesWithReactions, _messages) : null,
                QuestionSharePercent = hasText ? PercentageShares.Of(_questions, _textMessages) : null,
                MonologueSharePercent = hasMessages ? PercentageShares.Of(_monologueMessages, _messages) : null,
                ActiveDays = _activeDays.Count(day => day >= periodStart),
            };
        }
    }
}
