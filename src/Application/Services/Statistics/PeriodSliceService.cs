using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Services.Statistics;

public sealed class PeriodSliceService
{
    // Enough to flip between the presets just viewed without recomputing them.
    private const int CacheCapacity = 4;

    private const string BoundFormat = "O";

    private readonly SliceCache _cache = new(CacheCapacity);

    /// <summary>
    /// <see cref="AnalysisPeriod.AllTime"/> hands back <paramref name="source"/> itself; null when no message falls in
    /// the period.
    /// </summary>
    /// <param name="today">The statistics day running now, not the calendar date.</param>
    public Task<DialogAnalysisResult?> GetSliceAsync(
        DialogAnalysisResult source, AnalysisPeriod period, DateOnly today,
        StatisticsSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(period);
        ArgumentNullException.ThrowIfNull(settings);

        if (period.Bounds(today) is not { } bounds)
            return Task.FromResult<DialogAnalysisResult?>(source);

        return _cache.GetOrBuildAsync(
            BuildCacheKey(source, bounds, settings),
            () => BuildPeriodSlice(source, bounds, settings, cancellationToken),
            cancellationToken);
    }

    /// <summary>Null for a period without messages, as the period filter counts them: one of service messages alone has
    /// no one's.</summary>
    public static DialogAnalysisResult? BuildPeriodSlice(
        DialogAnalysisResult source, PeriodBounds bounds,
        StatisticsSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(settings);

        var configuration = settings.ToConfiguration().WithSourceOf(source.Configuration);
        var messages = source.Messages.Where(message => bounds.Contains(message.Date, configuration.DayBoundary)).ToList();
        if (!DialogAnalysisResult.HasAnalyzableMessages(messages))
            return null;

        return new DialogAnalysisResult(
            source.TargetDialogId, source.TargetDialogName, messages, source.Users,
            configuration, source.DialogKind, source.Roster,
            participantOrder: source.Users.Select(user => user.Id).ToList(),
            window: DaysCoveredByHistory(source, bounds, configuration.DayBoundary),
            pollParticipants: source.Polls.Participants,
            cancellationToken: cancellationToken);
    }

    // A period counts only the days the history covers: the year a chat began starts on its first message, and the days
    // after its last message are no silence yet.
    private static TimePeriod DaysCoveredByHistory(DialogAnalysisResult source, PeriodBounds bounds, DayBoundary dayBoundary)
    {
        var history = source.WholeDialogStatistics.DateStatistics;

        var periodFirstDay = bounds.From;
        var periodLastDay = bounds.To.AddDays(-1);
        var historyFirstDay = dayBoundary.DayOf(history.FirstMessageDate);
        var historyLastDay = dayBoundary.DayOf(history.LastMessageDate);

        return new TimePeriod(
            periodFirstDay > historyFirstDay ? periodFirstDay : historyFirstDay,
            periodLastDay < historyLastDay ? periodLastDay : historyLastDay);
    }

    // The source's own id keeps a reloaded dialog from being served a slice of its previous load.
    private static string BuildCacheKey(DialogAnalysisResult source, PeriodBounds bounds, StatisticsSettings settings) =>
        SliceCache.KeyOf(
            source.Id,
            bounds.From.ToString(BoundFormat, CultureInfo.InvariantCulture),
            bounds.To.ToString(BoundFormat, CultureInfo.InvariantCulture),
            settings.Serialize());
}
