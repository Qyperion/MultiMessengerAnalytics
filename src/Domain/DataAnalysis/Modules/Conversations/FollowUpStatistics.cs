using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

/// <summary>Two messages in a row from one author, nobody else writing between: from
/// <see cref="StatisticsConstants.FollowUps.MinGap"/> apart on the same statistics day the second is a follow-up, with at
/// least <see cref="StatisticsConstants.FollowUps.SilenceMinDays"/> statistics days without a message between them a
/// return after a silence. A pause that crosses the day boundary with fewer days between is neither.</summary>
public sealed class FollowUpStatistics
{
    public IReadOnlyList<FollowUpUserResult> UsersResults { get; } = [];

    /// <summary>Every clock year from the first turn to the last, oldest first; a turn counts toward the year of its
    /// first message.</summary>
    public IReadOnlyList<FollowUpYear> Years { get; } = [];

    /// <summary>Turns holding at least <see cref="StatisticsConstants.FollowUps.MinRunFollowUps"/> follow-ups, the most
    /// first and, among equals, the newer first.</summary>
    public IReadOnlyList<FollowUpRun> MostFollowUpRuns { get; } = [];

    /// <summary>The longest silences first: the most days, then the longest pause.</summary>
    public IReadOnlyList<RewriteAfterSilence> LongestRewrites { get; } = [];

    internal FollowUpStatistics(
        IReadOnlyList<Message> orderedMessages, IReadOnlyList<MessageRun> runs, IReadOnlyCollection<User> users, DayBoundary dayBoundary)
    {
        ArgumentNullException.ThrowIfNull(orderedMessages);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(users);

        var tallies = new Dictionary<string, Tally>(StringComparer.Ordinal);
        var years = new SortedDictionary<int, YearTally>();
        var rewrites = new List<RewriteAfterSilence>();
        var followUpRuns = new List<FollowUpRun>();

        foreach (var run in runs)
        {
            if (!tallies.TryGetValue(run.UserId, out var tally))
                tallies[run.UserId] = tally = new Tally();

            CountRun(orderedMessages, run, dayBoundary, tally, years, rewrites, followUpRuns);
        }

        UsersResults = users
            .Select(user => ResultOf(user, tallies.GetValueOrDefault(user.Id) ?? new Tally()))
            .ToList();

        Years = years.Count == 0 ? [] : BuildYears(years);

        MostFollowUpRuns = followUpRuns
            .OrderByDescending(run => run.FollowUpsCount)
            .ThenByDescending(run => run.Start)
            .Take(StatisticsConstants.FollowUps.TopRunsCount)
            .ToList();

        LongestRewrites = rewrites
            .OrderByDescending(rewrite => rewrite.SilenceDays)
            .ThenByDescending(rewrite => rewrite.Silence)
            .Take(StatisticsConstants.FollowUps.TopRewritesCount)
            .ToList();
    }

    private static void CountRun(
        IReadOnlyList<Message> orderedMessages, MessageRun run, DayBoundary dayBoundary, Tally tally,
        SortedDictionary<int, YearTally> years, List<RewriteAfterSilence> rewrites, List<FollowUpRun> followUpRuns)
    {
        int followUpsInRun = 0;
        Message? first = null;
        Message? previous = null;
        for (int index = run.StartIndex; index <= run.EndIndex; index++)
        {
            var message = orderedMessages[index];
            if (!message.IsAuthored)
                continue;

            first ??= message;
            if (previous is not null)
            {
                var gap = message.Date - previous.Date;
                int silenceDays = DaysWithoutAMessage(dayBoundary, previous.Date, message.Date);
                if (silenceDays >= StatisticsConstants.FollowUps.SilenceMinDays)
                {
                    tally.Rewrites++;
                    tally.LongestSilenceDays = Math.Max(tally.LongestSilenceDays, silenceDays);
                    rewrites.Add(new RewriteAfterSilence(run.UserId, previous.Date, message.Date, message.MessageId, silenceDays, gap));
                }
                else if (gap >= StatisticsConstants.FollowUps.MinGap && dayBoundary.DayOf(message.Date) == dayBoundary.DayOf(previous.Date))
                {
                    followUpsInRun++;
                    tally.FollowUpGaps.Add(gap);
                }
            }

            previous = message;
        }

        if (first is null)
            return;

        if (!years.TryGetValue(first.Date.Year, out var year))
            years[first.Date.Year] = year = new YearTally();

        tally.Turns++;
        year.Turns.Increment(run.UserId);
        tally.FollowUps += followUpsInRun;
        tally.MostFollowUpsInTurn = Math.Max(tally.MostFollowUpsInTurn, followUpsInRun);
        if (followUpsInRun > 0)
        {
            tally.TurnsWithFollowUp++;
            year.TurnsWithFollowUp.Increment(run.UserId);
        }

        if (followUpsInRun >= StatisticsConstants.FollowUps.MinRunFollowUps)
            followUpRuns.Add(new FollowUpRun(run.UserId, first.Date, followUpsInRun, first.MessageId));
    }

    /// <summary>The statistics days strictly between the two, as a silence on the dates counts them.</summary>
    private static int DaysWithoutAMessage(DayBoundary dayBoundary, DateTime before, DateTime after) =>
        (dayBoundary.DayOf(after) - dayBoundary.DayOf(before)).Days - 1;

    private static FollowUpUserResult ResultOf(User user, Tally tally) => new()
    {
        UserId = user.Id,
        Username = user.FullName,
        FollowUpsCount = tally.FollowUps,
        FollowUpTurnsPercentage = PercentageShares.Of(tally.TurnsWithFollowUp, tally.Turns),
        MostFollowUpsInTurn = tally.MostFollowUpsInTurn,
        MedianFollowUpGap = tally.FollowUpGaps.Count == 0 ? null : tally.FollowUpGaps.Median(gap => gap),
        RewritesAfterSilenceCount = tally.Rewrites,
        LongestSilenceDays = tally.LongestSilenceDays,
    };

    private static List<FollowUpYear> BuildYears(SortedDictionary<int, YearTally> years)
    {
        var built = new List<FollowUpYear>();
        for (int year = years.Keys.First(); year <= years.Keys.Last(); year++)
        {
            var tally = years.GetValueOrDefault(year) ?? new YearTally();
            built.Add(new FollowUpYear(year, tally.Turns, tally.TurnsWithFollowUp));
        }

        return built;
    }

    private sealed class Tally
    {
        public int Turns { get; set; }
        public int TurnsWithFollowUp { get; set; }
        public int FollowUps { get; set; }
        public int MostFollowUpsInTurn { get; set; }
        public List<TimeSpan> FollowUpGaps { get; } = [];
        public int Rewrites { get; set; }
        public int LongestSilenceDays { get; set; }
    }

    private sealed class YearTally
    {
        public Dictionary<string, int> Turns { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, int> TurnsWithFollowUp { get; } = new(StringComparer.Ordinal);
    }
}

public sealed record FollowUpUserResult
{
    public required string UserId { get; init; }
    public required string Username { get; init; }

    public int FollowUpsCount { get; init; }

    /// <summary>Of the person's turns, the runs of their messages with nobody else writing between: those holding at
    /// least one follow-up.</summary>
    public double FollowUpTurnsPercentage { get; init; }

    public int MostFollowUpsInTurn { get; init; }

    /// <summary>The pause before a follow-up, the median over the person's follow-ups; null without any.</summary>
    public TimeSpan? MedianFollowUpGap { get; init; }

    public int RewritesAfterSilenceCount { get; init; }
    public int LongestSilenceDays { get; init; }
}

public sealed record FollowUpYear(
    int Year, IReadOnlyDictionary<string, int> TurnsByUserId, IReadOnlyDictionary<string, int> TurnsWithFollowUpByUserId)
{
    /// <summary>Of these people's turns that year, the share holding a follow-up, 0..100; null under
    /// <see cref="StatisticsConstants.FollowUps.MinTurnsPerYear"/> turns, too few to tell a habit.</summary>
    public double? TurnsWithFollowUpPercentage(IEnumerable<string> userIds)
    {
        ArgumentNullException.ThrowIfNull(userIds);

        int turns = 0;
        int withFollowUp = 0;
        foreach (var userId in userIds)
        {
            turns += TurnsByUserId.GetValueOrDefault(userId);
            withFollowUp += TurnsWithFollowUpByUserId.GetValueOrDefault(userId);
        }

        return turns < StatisticsConstants.FollowUps.MinTurnsPerYear ? null : PercentageShares.Of(withFollowUp, turns);
    }
}

public sealed record FollowUpRun(string UserId, DateTime Start, int FollowUpsCount, string FirstMessageId);

/// <param name="SilenceStart">The author's last message before the silence.</param>
/// <param name="SilenceDays">The statistics days without a message between the two, as a silence on the dates counts them.</param>
public sealed record RewriteAfterSilence(
    string UserId, DateTime SilenceStart, DateTime ReturnDate, string ReturnMessageId, int SilenceDays, TimeSpan Silence);
