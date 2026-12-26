using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Signals;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;

/// <summary>Judged against the scope's last active day, never the wall clock.</summary>
public static class ChatSignals
{
    /// <param name="isNonHuman">These chats get no signal and leave the newcomer ranking, so a bot never pushes a person
    /// down it; the anchor still spans them.</param>
    /// <param name="isStale">These chats, whose summaries miss newer messages, get no signal of their own but stay in the
    /// newcomer ranking with the days they were summarized up to, as every other number of the result does.</param>
    /// <returns>At most one signal of a kind per chat; none for chats below the ranking floor.</returns>
    public static IReadOnlyList<ChatSignal> Detect(
        GlobalAnalysisResult result, Func<ChatSummary, bool>? isNonHuman = null, Func<ChatSummary, bool>? isStale = null)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.CorpusEnd is null || AnchorDay(result) is not { } anchor)
            return [];

        var chats = result.ChatRows
            .Where(row => !row.IsBelowRankingFloor
                && row.Summary.All.MessagesPerDay.Count > 0
                && isNonHuman?.Invoke(row.Summary) != true)
            .Select(row => new DaySeries(row.Summary))
            .ToList();

        var newcomerWindowStart = anchor.AddDays(-NewcomerWindowDays + 1);
        var newcomerWindowCounts = chats.Select(chat => chat.Count(newcomerWindowStart, anchor)).ToList();

        var signals = new List<ChatSignal>();
        for (int i = 0; i < chats.Count; i++)
        {
            var chat = chats[i];
            if (isStale?.Invoke(chat.Summary) == true)
                continue;

            ChatSignal?[] candidates =
            [
                Quiet(chat, anchor),
                Cooling(chat, anchor),
                Busier(chat, anchor),
                Returned(chat, anchor),
                Newcomer(chat, anchor, newcomerWindowCounts[i], newcomerWindowCounts),
                Streak(chat, anchor),
                Milestone(chat, anchor),
            ];
            signals.AddRange(candidates.OfType<ChatSignal>());
        }

        return signals;
    }

    public static DateTime? AnchorDay(GlobalAnalysisResult result) => result.Coverage?.End;

    private static double StrengthOf(double thresholdRatio) => thresholdRatio <= 0 ? 0 : Math.Max(0, 1 - 1 / thresholdRatio);

    private static QuietSignal? Quiet(DaySeries chat, DateTime anchor)
    {
        int quietDays = (anchor - chat.LastDay).Days;
        if (quietDays is < QuietMinDays or > QuietMaxDays)
            return null;

        if (!new MonthBlocks(chat, chat.LastDay.AddDays(-SteadyYearDays + 1), chat.LastDay).IsSteady)
            return null;

        int historyDays = (chat.LastDay - chat.FirstDay).Days + 1;
        double typicalGapDays = (double)historyDays / chat.ActiveDaysCount;
        double rhythmThresholdDays = QuietTypicalGapMultiplier * typicalGapDays;
        double? rhythmStrength = chat.ActiveDaysCount >= QuietMinActiveDays && quietDays >= rhythmThresholdDays
            ? StrengthOf(quietDays / rhythmThresholdDays)
            : null;

        int paceMessages = chat.Count(chat.LastDay.AddDays(-QuietPaceWindowDays + 1), chat.LastDay);
        double expectedMessages = (double)paceMessages / QuietPaceWindowDays * quietDays;
        double? paceStrength = expectedMessages >= QuietMinExpectedMessages
            ? StrengthOf(expectedMessages / QuietMinExpectedMessages)
            : null;

        if (rhythmStrength is null && paceStrength is null)
            return null;

        var (rule, strength) = (rhythmStrength ?? -1) >= (paceStrength ?? -1)
            ? (QuietRule.LongTermRhythm, rhythmStrength ?? 0)
            : (QuietRule.ExpectedMessages, paceStrength ?? 0);
        return new QuietSignal(chat.Ref, strength, quietDays, rule, typicalGapDays, expectedMessages);
    }

    private static CoolingSignal? Cooling(DaySeries chat, DateTime anchor)
    {
        var windowStart = anchor.AddDays(-CoolingWindowDays + 1);
        var baselineEnd = windowStart.AddDays(-1);
        var baselineStart = baselineEnd.AddDays(-CoolingBaselineDays + 1);
        if (chat.FirstDay > baselineStart)
            baselineStart = chat.FirstDay;

        int baselineDays = (baselineEnd - baselineStart).Days + 1;
        if (baselineDays < CoolingMinBaselineDays)
            return null;

        int recentMessages = chat.Count(windowStart, anchor);
        double usualPerMonth = new MonthBlocks(chat, baselineStart, baselineEnd).MedianMessagesPerMonth;
        if (recentMessages < 1 || usualPerMonth < CoolingMinUsualMessagesPerMonth)
            return null;

        double usualPerWindow = usualPerMonth * CoolingWindowDays / DaysPerMonth;
        double shareOfUsual = recentMessages / usualPerWindow;
        if (shareOfUsual > CoolingMaxShareOfUsual)
            return null;

        return new CoolingSignal(
            chat.Ref,
            StrengthOf(CoolingMaxShareOfUsual / shareOfUsual),
            recentMessages,
            recentMessages * DaysPerMonth / CoolingWindowDays,
            usualPerMonth);
    }

    // Months stay on the clock, as MonthlyActivity is.
    private static BusierSignal? Busier(DaySeries chat, DateTime anchor)
    {
        var lastFullMonth = anchor.StartOfMonth().AddMonths(-1);
        var firstMonth = chat.Summary.FirstMessageDate.StartOfMonth();
        int historyMonths = firstMonth.MonthsUntil(lastFullMonth);

        var monthly = chat.Summary.All.MonthlyActivity
            .ToDictionary(month => new DateTime(month.Year, month.Month, 1), month => month.MessagesCount);
        int messagesCount = monthly.GetValueOrDefault(lastFullMonth);
        if (messagesCount < BusierMinMessages || historyMonths < BusierMinMonths)
            return null;

        DateTime? since = null;
        for (var month = lastFullMonth.AddMonths(-1); month >= firstMonth; month = month.AddMonths(-1))
        {
            if (monthly.GetValueOrDefault(month) >= messagesCount)
            {
                since = month;
                break;
            }
        }

        int recordMonths = since is { } sinceMonth ? sinceMonth.MonthsUntil(lastFullMonth) : historyMonths;
        if (recordMonths < BusierMinMonths)
            return null;

        return new BusierSignal(chat.Ref, StrengthOf((double)recordMonths / BusierMinMonths), lastFullMonth, messagesCount, since);
    }

    private static ReturnedSignal? Returned(DaySeries chat, DateTime anchor)
    {
        var windowStart = anchor.AddDays(-ReturnedWithinDays);
        int pauseDays = 0;
        int pauseIndex = -1;
        for (int i = 0; i < chat.Gaps.Length; i++)
        {
            if (chat.Days[i + 1] >= windowStart && chat.Gaps[i] > pauseDays)
            {
                pauseDays = chat.Gaps[i];
                pauseIndex = i;
            }
        }
        if (pauseIndex < 0)
            return null;

        double medianGapDays = pauseIndex > 0 ? chat.Gaps.Take(pauseIndex).Median(gap => gap) : 1;
        double thresholdDays = Math.Max(ReturnedMinPauseDays, ReturnedMedianGapMultiplier * medianGapDays);
        if (pauseDays < thresholdDays)
            return null;

        var backOn = chat.Days[pauseIndex + 1];
        int messagesSince = chat.Count(backOn, anchor);
        if (messagesSince < ReturnedMinMessages)
            return null;

        return new ReturnedSignal(chat.Ref, StrengthOf(pauseDays / thresholdDays), pauseDays, backOn, messagesSince);
    }

    private static NewcomerSignal? Newcomer(DaySeries chat, DateTime anchor, int windowCount, IReadOnlyList<int> scopeWindowCounts)
    {
        if ((anchor - chat.FirstDay).Days > NewcomerMaxAgeDays || windowCount == 0)
            return null;

        int rank = 1 + scopeWindowCounts.Count(count => count > windowCount);
        if (rank > NewcomerTopCount)
            return null;

        return new NewcomerSignal(chat.Ref, StrengthOf((double)NewcomerTopCount / rank), chat.FirstDay, rank);
    }

    private static StreakSignal? Streak(DaySeries chat, DateTime anchor)
    {
        var runs = DayRuns.Of(chat.Days);

        var current = runs[^1];
        if (current.EndOfPeriod < anchor.AddDays(-1))
            return null;

        int days = current.PeriodDuration;
        var earlier = runs.Take(runs.Count - 1);
        bool isRecord = earlier.All(run => run.PeriodDuration <= days);
        if (days < StreakMinDays && !(isRecord && days >= StreakMinRecordDays))
            return null;

        var longestSince = earlier
            .Where(run => run.PeriodDuration >= days)
            .Select(run => (DateTime?)run.EndOfPeriod)
            .LastOrDefault();
        double ratio = Math.Max((double)days / StreakMinDays, isRecord ? StreakRecordRatio : 0);
        return new StreakSignal(chat.Ref, StrengthOf(ratio), days, longestSince);
    }

    private static MilestoneSignal? Milestone(DaySeries chat, DateTime anchor)
    {
        var windowStart = anchor.AddDays(-MilestoneWindowDays + 1);
        int total = chat.TotalCount;
        int beforeWindow = total - chat.Count(windowStart, anchor);
        int milestone = total / MilestoneStepMessages * MilestoneStepMessages;
        if (milestone == 0 || beforeWindow >= milestone)
            return null;

        int running = beforeWindow;
        var crossedOn = anchor;
        for (int i = chat.IndexAtOrAfter(windowStart); i < chat.Days.Length; i++)
        {
            running += chat.Counts[i];
            if (running >= milestone)
            {
                crossedOn = chat.Days[i];
                break;
            }
        }

        return new MilestoneSignal(
            chat.Ref, StrengthOf(1 + milestone / MilestoneStrengthScaleMessages), milestone, crossedOn);
    }

    /// <summary>Blocks of 365/12 days counted back from the span's end, so it need not start on a month.</summary>
    private sealed class MonthBlocks
    {
        private readonly double _blockDays;

        public MonthBlocks(DaySeries chat, DateTime from, DateTime to)
        {
            if (chat.FirstDay > from)
                from = chat.FirstDay;

            int days = Math.Max(1, (to - from).Days + 1);
            Counts = new int[Math.Max(1, (int)Math.Round(days / DaysPerMonth, MidpointRounding.ToEven))];
            _blockDays = (double)days / Counts.Length;
            for (int i = chat.IndexAtOrAfter(from); i < chat.Days.Length && chat.Days[i] <= to; i++)
                Counts[Math.Min(Counts.Length - 1, (int)((to - chat.Days[i]).Days / _blockDays))] += chat.Counts[i];
        }

        public int[] Counts { get; }

        /// <summary>A median, so a burst in a few months does not lift it.</summary>
        public double MedianMessagesPerMonth => Counts.Median(count => count) * DaysPerMonth / _blockDays;

        public bool IsSteady
        {
            get
            {
                int activeMonths = Counts.Count(count => count > 0);
                int maxShareDivisor = Counts.Length < SteadyHalfYearMonths
                    ? SteadyMaxMonthShareDivisorUnderHalfYear
                    : SteadyMaxMonthShareDivisor;
                return Counts.Length >= SteadyMinMonths
                    && activeMonths * 12 >= SteadyMinActiveMonthsOfTwelve * Counts.Length
                    && Counts.Max() * maxShareDivisor <= Counts.Sum();
            }
        }
    }

    private sealed class DaySeries
    {
        // _runningTotals[i] holds the messages of the days before Days[i].
        private readonly int[] _runningTotals;

        public DaySeries(ChatSummary summary)
        {
            Summary = summary;
            Ref = GlobalChatRef.Of(summary);

            var perDay = summary.All.MessagesPerDay;
            Days = [.. perDay.Select(day => day.Date)];
            Counts = [.. perDay.Select(day => day.MessagesCount)];
            Gaps = [.. Days.Skip(1).Select((day, index) => (day - Days[index]).Days)];

            _runningTotals = new int[Days.Length + 1];
            for (int i = 0; i < Counts.Length; i++)
                _runningTotals[i + 1] = _runningTotals[i] + Counts[i];
        }

        public ChatSummary Summary { get; }
        public GlobalChatRef Ref { get; }

        /// <summary>Ascending and distinct.</summary>
        public DateTime[] Days { get; }

        public int[] Counts { get; }
        public int[] Gaps { get; }

        public DateTime FirstDay => Days[0];
        public DateTime LastDay => Days[^1];
        public int ActiveDaysCount => Days.Length;
        public int TotalCount => _runningTotals[^1];

        public int IndexAtOrAfter(DateTime day)
        {
            int index = Array.BinarySearch(Days, day);
            return index >= 0 ? index : ~index;
        }

        /// <summary>Both ends included.</summary>
        public int Count(DateTime from, DateTime to)
        {
            if (to < from)
                return 0;

            int last = Array.BinarySearch(Days, to);
            int end = last >= 0 ? last + 1 : ~last;
            return _runningTotals[end] - _runningTotals[IndexAtOrAfter(from)];
        }
    }
}
