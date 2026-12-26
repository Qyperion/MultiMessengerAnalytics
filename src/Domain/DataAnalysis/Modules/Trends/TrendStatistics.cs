using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

public sealed class TrendStatistics
{
    public IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<TrendSeries>> Summaries { get; private set; }
    public IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<CompositionPeriod>> Composition { get; private set; }
    public IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<SessionTrendPeriod>> SessionTrends { get; private set; }
    public IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<BalanceTrendPeriod>> Balance { get; private set; }
    public IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<InitiativeTrendPeriod>> Initiative { get; private set; }
    public IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<ReplyTrendPeriod>> ReplyTrends { get; private set; }
    public IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<PeriodHighlight>> PeriodHighlights { get; private set; }
    public IReadOnlyList<HourlyYearActivity> HourlyByYear { get; private set; } = [];
    public IReadOnlyList<WeekdayYearActivity> WeekdayByYear { get; private set; } = [];

    public TrendStatistics(
        DialogAnalysisContext context,
        IReadOnlyCollection<User> users,
        IReadOnlyList<DialogSession> sessions)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(sessions);

        var ordered = context.OrderedMessages;
        var configuration = context.Configuration;
        if (!ordered.Any(message => message.IsAuthored))
        {
            Summaries = TrendGroupings.BuildAll<TrendSeries>(_ => []);
            Composition = TrendGroupings.BuildAll<CompositionPeriod>(_ => []);
            SessionTrends = TrendGroupings.BuildAll<SessionTrendPeriod>(_ => []);
            Balance = TrendGroupings.BuildAll<BalanceTrendPeriod>(_ => []);
            Initiative = TrendGroupings.BuildAll<InitiativeTrendPeriod>(_ => []);
            ReplyTrends = TrendGroupings.BuildAll<ReplyTrendPeriod>(_ => []);
            PeriodHighlights = TrendGroupings.BuildAll<PeriodHighlight>(_ => []);
            return;
        }

        var attributableUserIds = users.ToAttributableUserIds();
        var userIdToName = ParticipantNames.ById(users);

        var monologueFlags = MonologueDetector.BuildInMonologueFlags(ordered, context.MonologueRuns, configuration.MonologueMinLength);
        var metrics = MessageMetricsBuilder.Build(context.Facts, configuration, monologueFlags);
        // A service line is no one's message: only Composition counts it, in a category of its own.
        var authored = metrics.FindAll(metric => metric.Message.IsAuthored);

        // The history runs from its first authored message to its last: a service line can stand years off, as Telegram's
        // "joined Telegram" does.
        var messageRange = new TrendDateRange(authored[0].Message.Date, authored[^1].Message.Date);

        Summaries = TrendSummariesBuilder.Build(authored, attributableUserIds, userIdToName, messageRange, configuration.DayBoundary);
        Composition = CompositionBuilder.Build(metrics, messageRange);
        SessionTrends = SessionTrendsBuilder.Build(sessions, attributableUserIds);
        Balance = BalanceBuilder.Build(authored, attributableUserIds, messageRange);
        Initiative = InitiativeTrendsBuilder.Build(context.InitiativeEvents, attributableUserIds);
        ReplyTrends = ReplyTrendsBuilder.Build(context.ReplyPairs, ordered);
        PeriodHighlights = PeriodHighlightsBuilder.Build(authored, messageRange);
        (HourlyByYear, WeekdayByYear) = YearMatricesBuilder.Build(authored.ConvertAll(metric => metric.Message));
    }

    /// <summary>The same trends over the steps <paramref name="isKept"/> takes by their start.</summary>
    public TrendStatistics OverSteps(Func<DateTime, bool> isKept)
    {
        ArgumentNullException.ThrowIfNull(isKept);

        var kept = (TrendStatistics)MemberwiseClone();
        kept.Summaries = TrendGroupings.BuildAll<TrendSeries>(grouping =>
            [.. Summaries[grouping].Select(series => series with { Points = [.. series.Points.Where(point => isKept(point.PeriodStart))] })]);
        kept.Composition = Kept(Composition, period => period.PeriodStart);
        kept.SessionTrends = Kept(SessionTrends, period => period.PeriodStart);
        kept.Balance = Kept(Balance, period => period.PeriodStart);
        kept.Initiative = Kept(Initiative, period => period.PeriodStart);
        kept.ReplyTrends = Kept(ReplyTrends, period => period.PeriodStart);
        kept.PeriodHighlights = Kept(PeriodHighlights, period => period.PeriodStart);
        kept.HourlyByYear = [.. HourlyByYear.Where(year => isKept(new DateTime(year.Year, 1, 1)))];
        kept.WeekdayByYear = [.. WeekdayByYear.Where(year => isKept(new DateTime(year.Year, 1, 1)))];
        return kept;

        IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<TPeriod>> Kept<TPeriod>(
            IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<TPeriod>> periods, Func<TPeriod, DateTime> startOf) =>
            TrendGroupings.BuildAll<TPeriod>(grouping => [.. periods[grouping].Where(period => isKept(startOf(period)))]);
    }
}
