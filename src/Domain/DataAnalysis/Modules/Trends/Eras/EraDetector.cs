using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Eras;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

internal static class EraDetector
{
    // Floors under the logs: an answer within 3 s counts as one of 3 s and a mean under one character as one, so neither
    // runs off to minus infinity.
    private const double MinLoggedReplyMinutes = 0.05;
    private const double MinLoggedLengthChars = 1;

    // Noise below this is zero but for rounding, and every week is divided by it.
    private const double NegligibleNoise = 1e-9;

    private const double TypicalWeekLowQuantile = 0.25;
    private const double MedianQuantile = 0.5;
    private const double TypicalWeekHighQuantile = 0.75;

    /// <param name="penaltyFactor">Times the BIC price of a change: one mean per measure and the place of the change.</param>
    public static EraAnalysis Analyze(IReadOnlyList<EraPeriod> periods, IReadOnlyList<EraDimension> dimensions, double penaltyFactor)
    {
        if (periods.Count < 2 * MinWeeksInEra || periods.All(period => period.Messages == 0))
            return new EraAnalysis(periods, []);

        var scored = Scored(periods, dimensions);
        var bounds = WithoutShortEras(Bounds(periods.Count, scored, penaltyFactor), periods, dimensions, scored);

        var eras = new List<Era>();
        for (int index = 0; index < bounds.Count - 1; index++)
        {
            var era = BuildEra(index, bounds[index], bounds[index + 1], periods, dimensions);
            eras.Add(index == 0 ? era : era with { Shifts = ShiftsBetween(eras[^1], era, scored) });
        }

        return new EraAnalysis(periods, eras);
    }

    /// <returns>By measure, every week's value in units of the measure's week-to-week noise; a measure with too few
    /// known weeks is left out.</returns>
    public static List<(EraDimension Dimension, double?[] Scores)> Scored(
        IReadOnlyList<EraPeriod> periods, IReadOnlyList<EraDimension> dimensions) =>
    [
        .. dimensions.SelectMany(dimension =>
            Standardize([.. periods.Select(period => Transformed(dimension, period))]) is { } scores
                ? new[] { (Dimension: dimension, Scores: scores) }
                : []),
    ];

    /// <returns>The first week of every era and, last, the number of weeks.</returns>
    public static List<int> Bounds(int weeks, IReadOnlyList<(EraDimension Dimension, double?[] Scores)> scored, double penaltyFactor)
    {
        double penalty = penaltyFactor * (scored.Count + 1) * Math.Log(weeks);
        return [0, .. Pelt.ChangePoints([.. scored.Select(item => item.Scores)], MinWeeksInEra, penalty), weeks];
    }

    /// <summary>An era between two others that is shorter than <see cref="StatisticsConstants.Eras.MinWeeksOfInnerEra"/>
    /// does not stand on its own. Between two eras of the same level it folds into them, the three becoming one; between
    /// two that differ, the stretch of the three is cut once more, where that cut costs least, if the two sides of it
    /// then differ in a measure worth naming. Folding comes first, so a short era next to a folded one is weighed against
    /// the whole of it. An era at either end of the history stays.</summary>
    public static List<int> WithoutShortEras(
        List<int> bounds, IReadOnlyList<EraPeriod> periods, IReadOnlyList<EraDimension> dimensions,
        IReadOnlyList<(EraDimension Dimension, double?[] Scores)> scored)
    {
        List<int> folded = [.. bounds];
        while (true)
        {
            if (FirstEpisode(folded, periods, dimensions) is { } episode)
            {
                folded.RemoveRange(episode, 2);
                continue;
            }

            if (ShortestInnerEra(folded) is not { } era)
                return folded;

            int before = folded[era - 1], end = folded[era + 2];
            folded.RemoveRange(era, 2);
            if (Pelt.BestCut([.. scored.Select(item => item.Scores)], before, end, MinWeeksInEra) is { } cut
                && Moved(Slice(periods, before, cut), Slice(periods, cut, end), dimensions))
                folded.Insert(era, cut);
        }
    }

    // Era k runs from bounds[k] to bounds[k + 1]; the inner eras are those with an era on either side.
    private static IEnumerable<int> ShortInnerEras(List<int> bounds) => Enumerable.Range(1, Math.Max(0, bounds.Count - 3))
        .Where(era => bounds[era + 1] - bounds[era] < MinWeeksOfInnerEra);

    private static int? FirstEpisode(List<int> bounds, IReadOnlyList<EraPeriod> periods, IReadOnlyList<EraDimension> dimensions) =>
        ShortInnerEras(bounds)
            .Where(era => !Moved(Slice(periods, bounds[era - 1], bounds[era]), Slice(periods, bounds[era + 1], bounds[era + 2]), dimensions))
            .Select(era => (int?)era)
            .FirstOrDefault();

    private static int? ShortestInnerEra(List<int> bounds) => ShortInnerEras(bounds)
        .OrderBy(era => bounds[era + 1] - bounds[era])
        .Select(era => (int?)era)
        .FirstOrDefault();

    private static bool Moved(IReadOnlyList<EraPeriod> before, IReadOnlyList<EraPeriod> after, IReadOnlyList<EraDimension> dimensions)
    {
        var from = LevelsOf(before, dimensions);
        var to = LevelsOf(after, dimensions);
        return dimensions.Any(dimension => from[dimension] is { } level && to[dimension] is { } next && IsWorthNaming(dimension, level, next));
    }

    private static double? Transformed(EraDimension dimension, EraPeriod period) => period.ValueOf(dimension) is { } value
        ? dimension switch
        {
            EraDimension.Volume => Math.Log(1 + value / VolumeSoftening),
            EraDimension.ReplyTime => Math.Log(Math.Max(value, MinLoggedReplyMinutes)),
            EraDimension.MessageLength => Math.Log(Math.Max(value, MinLoggedLengthChars)),
            EraDimension.ActiveMembers => Math.Sqrt(value),
            _ => value,
        }
        : null;

    // The noise is read from the differences of neighbouring weeks, which a change of level leaves almost untouched;
    // the spread of the values themselves would count the eras' own distance as noise.
    private static double?[]? Standardize(double?[] values)
    {
        var known = values.OfType<double>().ToList();
        if (known.Count < MinKnownWeeks)
            return null;

        var steps = known.Zip(known.Skip(1), (current, next) => next - current).ToList();
        double noise = EraMath.MadToSigma * EraMath.MedianAbsoluteDeviation(steps, steps.Median(step => step)) / Math.Sqrt(2);
        if (noise < NegligibleNoise)
            noise = Math.Sqrt(steps.Sum(change => change * change) / steps.Count / 2);
        if (noise < NegligibleNoise)
            return null;

        double center = known.Median(value => value);
        return [.. values.Select(value => value is { } measured ? (double?)((measured - center) / noise) : null)];
    }

    private static List<EraPeriod> Slice(IReadOnlyList<EraPeriod> periods, int first, int end) =>
        [.. periods.Skip(first).Take(end - first)];

    private static Era BuildEra(int index, int first, int end, IReadOnlyList<EraPeriod> periods, IReadOnlyList<EraDimension> dimensions)
    {
        var own = Slice(periods, first, end);
        var perWeek = own.Select(period => (double)period.Messages).ToList();

        return new Era
        {
            Index = index,
            FirstPeriod = first,
            PeriodCount = own.Count,
            From = own[0].Start,
            To = EraWeeks.Next(own[^1].Start),
            Messages = own.Sum(period => period.Messages),
            Levels = LevelsOf(own, dimensions),
            TypicalMessagesLow = EraMath.Quantile(perWeek, TypicalWeekLowQuantile),
            TypicalMessagesHigh = EraMath.Quantile(perWeek, TypicalWeekHighQuantile),
            MedianMessages = EraMath.Quantile(perWeek, MedianQuantile),
        };
    }

    private static Dictionary<EraDimension, double?> LevelsOf(IReadOnlyList<EraPeriod> own, IReadOnlyList<EraDimension> dimensions)
    {
        int messages = own.Sum(period => period.Messages);
        int restarts = own.Sum(period => period.Restarts);
        int textMessages = own.Sum(period => period.TextMessages);

        double? LevelOf(EraDimension dimension) => dimension switch
        {
            EraDimension.Volume => (double)messages / own.Count,
            EraDimension.Balance => messages >= MinMessagesForEraShare
                ? (double)own.Sum(period => period.FirstParticipantMessages) / messages
                : null,
            EraDimension.ReplyTime => own.SelectMany(period => period.AnswerMinutes).ToList() is { Count: >= MinAnswersForEraMedian } answers
                ? answers.Median(minutes => minutes)
                : null,
            EraDimension.Initiative => restarts >= MinRestartsForEraShare
                ? (double)own.Sum(period => period.FirstParticipantRestarts) / restarts
                : null,
            EraDimension.MessageLength => textMessages >= MinMessagesForEraShare
                ? (double)own.Sum(period => period.TextChars) / textMessages
                : null,
            EraDimension.ActiveMembers => own.Average(period => period.ActiveMembers),
            _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, null),
        };

        return dimensions.ToDictionary(dimension => dimension, LevelOf);
    }

    private static List<EraShift> ShiftsBetween(
        Era before, Era after, IReadOnlyList<(EraDimension Dimension, double?[] Scores)> scored)
    {
        var shifts = new List<EraShift>();
        foreach (var (dimension, scores) in scored)
        {
            if (before.LevelOf(dimension) is not { } from || after.LevelOf(dimension) is not { } to
                || MeanOf(scores, before) is not { } fromScore || MeanOf(scores, after) is not { } toScore
                || !IsWorthNaming(dimension, from, to))
                continue;

            shifts.Add(new EraShift(dimension, from, to, Math.Abs(toScore - fromScore)));
        }

        return [.. shifts.OrderByDescending(shift => shift.Score)];
    }

    private static double? MeanOf(double?[] scores, Era era)
    {
        var own = scores.Skip(era.FirstPeriod).Take(era.PeriodCount).OfType<double>().ToList();
        return own.Count > 0 ? own.Average() : null;
    }

    public static bool IsWorthNaming(EraDimension dimension, double from, double to) => dimension switch
    {
        EraDimension.Volume => RatioOf(from, to) >= MinVolumeRatio,
        EraDimension.Balance or EraDimension.Initiative => Math.Abs(to - from) >= MinShareShift,
        EraDimension.ReplyTime => RatioOf(from, to) >= MinReplyTimeRatio,
        EraDimension.MessageLength => RatioOf(from, to) >= MinLengthRatio && Math.Abs(to - from) >= MinLengthShiftChars,
        EraDimension.ActiveMembers => RatioOf(from, to) >= MinActiveMembersRatio && Math.Abs(to - from) >= MinActiveMembersShift,
        _ => false,
    };

    private static double RatioOf(double from, double to)
    {
        double low = Math.Min(from, to);
        return low <= 0 ? double.PositiveInfinity : Math.Max(from, to) / low;
    }
}
