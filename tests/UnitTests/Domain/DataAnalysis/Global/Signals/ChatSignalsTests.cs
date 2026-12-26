using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global.Signals;

public sealed class ChatSignalsTests
{
    private const double Precision = 1e-9;

    private static readonly DateTime Anchor = ChatSignalScenarios.Anchor;

    // Active on the anchor day only, so every scope below shares the same last active day.
    private static readonly ChatSummary AnchorChat = Summaries.FromDays("anchor", [On(Anchor, 10)]);

    private static (DateTime Day, int Count) On(DateTime day, int count = 1) => (day, count);

    private static IEnumerable<(DateTime Day, int Count)> Run(DateTime first, int activeDays, int perDay = 1, int everyDays = 1) =>
        Enumerable.Range(0, activeDays).Select(i => On(first.AddDays(i * everyDays), perDay));

    private static IReadOnlyList<ChatSignal> Detect(params ChatSummary[] chats) =>
        ChatSignals.Detect(new GlobalAnalysisResult([AnchorChat, .. chats]));

    private static IReadOnlyList<ChatSignal> SignalsOf(string id, params ChatSummary[] chats) =>
        [.. Detect(chats).Where(signal => signal.Chat.DialogId == id)];

    private static T? SignalOf<T>(string id, params ChatSummary[] chats) where T : ChatSignal =>
        SignalsOf(id, chats).OfType<T>().SingleOrDefault();

    // History days are exactly five per active day, and the pace before the last day stays far below the expected-messages
    // threshold, so only the long-term rhythm can fire.
    private static ChatSummary RareButRegular(string id, int quietDays, int activeDays = 40)
    {
        var lastDay = Anchor.AddDays(-quietDays);
        var first = lastDay.AddDays(-(5 * activeDays - 1));
        return Summaries.FromDays(id, [.. Run(first, activeDays - 1, everyDays: 5), On(lastDay)]);
    }

    // One message 1,000 days back stretches the history, so the long-term rhythm stays loose and only the pace of the
    // last 90 days can fire; a message every four days before them keeps the year steady.
    private static ChatSummary FrequentThenQuiet(string id, int quietDays, int perDay)
    {
        var lastDay = Anchor.AddDays(-quietDays);
        return Summaries.FromDays(id, [On(lastDay.AddDays(-1000)), .. Run(lastDay.AddDays(-364), 69, everyDays: 4), .. Run(lastDay.AddDays(-89), 90, perDay)]);
    }

    // Each count lands in its own 365/12-day month counted back from the last active day, over that month's last few
    // days; one message 1,000 days back keeps the year from shrinking to the chat's own history.
    private static ChatSummary YearByMonths(string id, int quietDays, params int[] monthCounts)
    {
        var lastDay = Anchor.AddDays(-quietDays);
        List<(DateTime Day, int Count)> days = [On(lastDay.AddDays(-1000))];
        for (int month = 0; month < monthCounts.Length; month++)
        {
            var monthEnd = lastDay.AddDays(-(int)Math.Ceiling(month * 365.0 / 12));
            int spread = Math.Min(monthCounts[month], 10);
            for (int i = 0; i < spread; i++)
                days.Add(On(monthEnd.AddDays(-i), monthCounts[month] / spread + (i == 0 ? monthCounts[month] % spread : 0)));
        }
        return Summaries.FromDays(id, days);
    }

    private static ChatSummary DailyThenQuiet(string id, int quietDays, int perDay)
    {
        var lastDay = Anchor.AddDays(-quietDays);
        return Summaries.FromDays(id, Run(lastDay.AddDays(-89), 90, perDay));
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(19, false)]
    public void Quiet_LongTermRhythm_FiresFromFourTypicalGaps(int quietDays, bool fires)
    {
        var signal = SignalOf<QuietSignal>("sonya", RareButRegular("sonya", quietDays));

        if (!fires)
        {
            signal.Should().BeNull();
            return;
        }

        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.Rule.Should().Be(QuietRule.LongTermRhythm);
        signal.QuietDays.Should().Be(20);
        signal.TypicalGapDays.Should().BeApproximately(5, Precision);
        signal.Strength.Should().Be(0);
    }

    [Fact]
    public void Quiet_LongTermRhythm_NeedsThirtyActiveDays()
    {
        SignalOf<QuietSignal>("short", RareButRegular("short", quietDays: 40, activeDays: 29)).Should().BeNull();
        SignalOf<QuietSignal>("enough", RareButRegular("enough", quietDays: 40, activeDays: 30)).Should().NotBeNull();
    }

    [Theory]
    [InlineData(15, true)]
    [InlineData(14, false)]
    public void Quiet_ExpectedMessages_FiresFromThirtyMissedMessages(int quietDays, bool fires)
    {
        var signal = SignalOf<QuietSignal>("vadym", FrequentThenQuiet("vadym", quietDays, perDay: 2));

        if (!fires)
        {
            signal.Should().BeNull();
            return;
        }

        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.Rule.Should().Be(QuietRule.ExpectedMessages);
        signal.ExpectedMessages.Should().BeApproximately(30, Precision);
        signal.Strength.Should().BeApproximately(0, Precision);
    }

    [Fact]
    public void Quiet_UnitesBothRules_OneSignalPerChat_NamedByTheStrongerRule()
    {
        // Arrange
        var rhythmOnly = RareButRegular("sonya", quietDays: 42);
        var paceOnly = FrequentThenQuiet("vadym", quietDays: 21, perDay: 3);
        var paceStronger = DailyThenQuiet("pace", quietDays: 20, perDay: 10);
        var rhythmStronger = DailyThenQuiet("rhythm", quietDays: 40, perDay: 1);

        // Act
        var quiet = Detect(rhythmOnly, paceOnly, paceStronger, rhythmStronger).OfType<QuietSignal>().ToList();

        // Assert
        using var _ = new AssertionScope();
        quiet.Should().OnlyHaveUniqueItems(signal => signal.Chat.DialogId);
        quiet.Single(signal => signal.Chat.DialogId == "sonya").Rule.Should().Be(QuietRule.LongTermRhythm);
        quiet.Single(signal => signal.Chat.DialogId == "vadym").Rule.Should().Be(QuietRule.ExpectedMessages);

        // Rhythm 20 / 4 = 5×, pace 10 × 20 / 30 = 6.7×.
        var pace = quiet.Single(signal => signal.Chat.DialogId == "pace");
        pace.Rule.Should().Be(QuietRule.ExpectedMessages);
        pace.Strength.Should().BeApproximately(1 - 30.0 / 200, Precision);
        pace.TypicalGapDays.Should().BeApproximately(1, Precision);

        // Rhythm 40 / 4 = 10×, pace 1 × 40 / 30 = 1.3×.
        var rhythm = quiet.Single(signal => signal.Chat.DialogId == "rhythm");
        rhythm.Rule.Should().Be(QuietRule.LongTermRhythm);
        rhythm.Strength.Should().BeApproximately(0.9, Precision);
        rhythm.ExpectedMessages.Should().BeApproximately(40, Precision);
    }

    [Theory]
    [InlineData(13, false)]
    [InlineData(14, true)]
    [InlineData(120, true)]
    [InlineData(121, false)]
    public void Quiet_CountsOnlySilencesFromFourteenToOneHundredTwentyDays(int quietDays, bool fires)
    {
        var signal = SignalOf<QuietSignal>("chat", DailyThenQuiet("chat", quietDays, perDay: 10));

        (signal is not null).Should().Be(fires);
    }

    [Theory]
    [InlineData(9, true)]
    [InlineData(8, false)]
    public void Quiet_NeedsMessagesInNineOfTheTwelveMonthsBefore(int activeMonths, bool fires)
    {
        int[] months = [.. Enumerable.Range(0, 12).Select(month => month < activeMonths ? 30 : 0)];

        var signal = SignalOf<QuietSignal>("viktor", YearByMonths("viktor", quietDays: 30, months));

        (signal is not null).Should().Be(fires);
        signal?.Rule.Should().Be(QuietRule.ExpectedMessages);
    }

    [Theory]
    [InlineData(55, true)]
    [InlineData(56, false)]
    public void Quiet_NeedsNoMonthHoldingOverAThirdOfTheYear(int lastMonthMessages, bool fires)
    {
        int[] months = [lastMonthMessages, .. Enumerable.Repeat(10, 11)];

        var signal = SignalOf<QuietSignal>("burst", YearByMonths("burst", quietDays: 40, months));

        (signal is not null).Should().Be(fires);
    }

    [Fact]
    public void Quiet_ChatYoungerThanThreeMonths_HasNoSteadyYear()
    {
        var lastDay = Anchor.AddDays(-20);

        var signal = SignalOf<QuietSignal>("new", Summaries.FromDays("new", Run(lastDay.AddDays(-59), 60, perDay: 10)));

        signal.Should().BeNull();
    }

    // The chat's whole history: each count in its own 365/12-day month counted back from the last active day, and one more
    // message on its first day.
    private static ChatSummary YoungByMonths(string id, int quietDays, params int[] monthCounts)
    {
        var lastDay = Anchor.AddDays(-quietDays);
        var firstDay = lastDay.AddDays(1 - (int)Math.Round(monthCounts.Length * 365.0 / 12, MidpointRounding.ToEven));
        return Summaries.FromDays(id,
            [On(firstDay), .. monthCounts.Select((count, month) => On(lastDay.AddDays(-(int)Math.Ceiling(month * 365.0 / 12)), count))]);
    }

    [Theory]
    [InlineData(true, 60, 45, 35)]
    [InlineData(true, 60, 20, 39)]
    [InlineData(false, 60, 20, 38)]
    [InlineData(false, 20, 120, 10)]
    [InlineData(true, 60, 30, 20, 20, 20)]
    [InlineData(false, 60, 30, 20, 20, 10, 10)]
    [InlineData(true, 40, 30, 20, 20, 10, 10)]
    public void Quiet_UnderHalfAYearOfHistory_AMonthMayHoldHalfOfIt_ThenAThird(bool fires, params int[] monthCounts)
    {
        var signal = SignalOf<QuietSignal>("young", YoungByMonths("young", quietDays: 40, monthCounts));

        (signal is not null).Should().Be(fires);
    }

    // Years of messages every other day, then a year of about five a month, then silence: the long-term average still
    // calls the chat lively although it had been fading for a year.
    private static ChatSummary FadedLongAgo(string id, int quietDays)
    {
        var lastDay = Anchor.AddDays(-quietDays);
        var fadingStart = lastDay.AddDays(-360);
        var busyStart = fadingStart.AddDays(-8 * 365);
        return Summaries.FromDays(id, [.. Run(busyStart, 4 * 365, perDay: 3, everyDays: 2), .. Run(fadingStart, 61, everyDays: 6)]);
    }

    [Fact]
    public void Quiet_FadedChat_IsCutByTheSilenceCeiling()
    {
        SignalOf<QuietSignal>("ivan", FadedLongAgo("ivan", quietDays: 129)).Should().BeNull();
    }

    [Fact]
    public void Quiet_FadedChat_WithinTheCeiling_StillFiresOnTheLongTermRhythm()
    {
        var signal = SignalOf<QuietSignal>("ivan", FadedLongAgo("ivan", quietDays: 100));

        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.Rule.Should().Be(QuietRule.LongTermRhythm);
        signal.Strength.Should().BeGreaterThan(0.9);
    }

    // The baseline is the days before the 90-day window, a year or a younger chat's whole history, with the same messages
    // on each. A year's 365/12-day months hold 30 or 31 days, seven of them 30, so its median month is 30 days' worth.
    private static ChatSummary CoolingChat(string id, int recentMessages, int perDay = 2, int baselineDays = 365)
    {
        var windowStart = Anchor.AddDays(-89);
        List<(DateTime Day, int Count)> days = [.. Run(windowStart.AddDays(-baselineDays), baselineDays, perDay)];
        if (recentMessages > 0)
            days.Add(On(Anchor.AddDays(-10), recentMessages));
        return Summaries.FromDays(id, days);
    }

    // Each count lands in its own 365/12-day month of the baseline year, counted back from the day before the window;
    // the year's first day carries one more message, so the baseline stays a full year.
    private static ChatSummary CoolingByMonths(string id, int recentMessages, params int[] monthCounts)
    {
        var baselineEnd = Anchor.AddDays(-90);
        List<(DateTime Day, int Count)> days = [On(baselineEnd.AddDays(-364)), On(Anchor.AddDays(-10), recentMessages)];
        for (int month = 0; month < monthCounts.Length; month++)
        {
            if (monthCounts[month] > 0)
                days.Add(On(baselineEnd.AddDays(-(int)Math.Ceiling(month * 365.0 / 12)), monthCounts[month]));
        }
        return Summaries.FromDays(id, days);
    }

    [Theory]
    [InlineData(71, true)]
    [InlineData(72, false)]
    [InlineData(0, false)]
    public void Cooling_FiresAtFortyPercentOfTheUsualMonth_WithAtLeastOneMessage(int recentMessages, bool fires)
    {
        var signal = SignalOf<CoolingSignal>("trofym", CoolingChat("trofym", recentMessages));

        if (!fires)
        {
            signal.Should().BeNull();
            return;
        }

        // A usual month of 60 gives 177.5 for the 90-day window.
        double usualPerWindow = 60 * 90 / (365.0 / 12);
        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.RecentMessagesCount.Should().Be(71);
        signal.RecentMessagesPerMonth.Should().BeApproximately(71 * (365.0 / 12) / 90, Precision);
        signal.UsualMessagesPerMonth.Should().BeApproximately(60, Precision);
        signal.Strength.Should().BeApproximately(1 - 71 / usualPerWindow / 0.4, Precision);
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(29, false)]
    public void Cooling_NeedsAUsualMonthOfThirty(int messagesPerMonth, bool fires)
    {
        int[] months = [.. Enumerable.Repeat(messagesPerMonth, 12)];

        var signal = SignalOf<CoolingSignal>("chat", CoolingByMonths("chat", recentMessages: 5, months));

        (signal is not null).Should().Be(fires);
    }

    [Fact]
    public void Cooling_ABurstInTheYearBefore_IsNotTheUsualPace()
    {
        // Seven quiet months and an old burst: about 137 a month on average, yet a usual month of 20.
        int[] months = [.. Enumerable.Repeat(20, 7), .. Enumerable.Repeat(300, 5)];

        var signal = SignalOf<CoolingSignal>("trofym", CoolingByMonths("trofym", recentMessages: 15, months));

        signal.Should().BeNull();
    }

    [Theory]
    [InlineData(90, true)]
    [InlineData(89, false)]
    public void Cooling_BaselineShrinksToTheChatsHistory_DownToNinetyDays(int baselineDays, bool fires)
    {
        var signal = SignalOf<CoolingSignal>("young", CoolingChat("young", recentMessages: 10, perDay: 2, baselineDays));

        // Three months of 30 days with 60 messages each.
        (signal is not null).Should().Be(fires);
        signal?.UsualMessagesPerMonth.Should().BeApproximately(60 * (365.0 / 12) / 30, Precision);
    }

    private static ChatSummary Monthly(string id, params (int Year, int Month, int Count)[] months) =>
        Summaries.FromDays(id, months.Select(month => On(new DateTime(month.Year, month.Month, 10), month.Count)));

    // January to August 2026 at ten a month, the given month raised to match September.
    private static ChatSummary RecordSeptember(string id, int septemberMessages, int? equalMonth = null) =>
        Monthly(id, [
            .. Enumerable.Range(1, 8).Select(month => (2026, month, month == equalMonth ? septemberMessages : 10)),
            (2026, 9, septemberMessages),
        ]);

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Busier_LastFullMonth_MustBeTheBiggestForSixMonths(int equalMonth, bool fires)
    {
        var signal = SignalOf<BusierSignal>("vadym", RecordSeptember("vadym", 60, equalMonth));

        if (!fires)
        {
            signal.Should().BeNull();
            return;
        }

        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.Month.Should().Be(new DateTime(2026, 9, 1));
        signal.MessagesCount.Should().Be(60);
        signal.Since.Should().Be(new DateTime(2026, 3, 1));
        signal.Strength.Should().Be(0);
    }

    [Fact]
    public void Busier_WithoutAnEarlierMonthAsBusy_IsTheBusiestEver()
    {
        var signal = SignalOf<BusierSignal>("vadym", RecordSeptember("vadym", 60));

        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.Since.Should().BeNull();
        signal.Strength.Should().BeApproximately(1 - 6.0 / 8, Precision);
    }

    [Theory]
    [InlineData(50, true)]
    [InlineData(49, false)]
    public void Busier_NeedsFiftyMessages(int septemberMessages, bool fires)
    {
        (SignalOf<BusierSignal>("chat", RecordSeptember("chat", septemberMessages)) is not null).Should().Be(fires);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Busier_NeedsSixMonthsOfHistory(int firstMonth, bool fires)
    {
        var chat = Monthly("young", [.. Enumerable.Range(firstMonth, 9 - firstMonth).Select(month => (2026, month, 10)), (2026, 9, 60)]);

        (SignalOf<BusierSignal>("young", chat) is not null).Should().Be(fires);
    }

    // Thirty active days at a steady gap, a pause, then five messages on the day back.
    private static ChatSummary ReturnedChat(string id, int pauseDays, int backDaysAgo = 3, int earlierGapDays = 1, int backMessages = 5)
    {
        var backOn = Anchor.AddDays(-backDaysAgo);
        var lastBefore = backOn.AddDays(-pauseDays);
        return Summaries.FromDays(id, [.. Run(lastBefore.AddDays(-29 * earlierGapDays), 30, everyDays: earlierGapDays), On(backOn, backMessages)]);
    }

    [Theory]
    [InlineData(60, true)]
    [InlineData(59, false)]
    public void Returned_FiresAfterSixtyDaysOfSilence(int pauseDays, bool fires)
    {
        var signal = SignalOf<ReturnedSignal>("daria", ReturnedChat("daria", pauseDays));

        if (!fires)
        {
            signal.Should().BeNull();
            return;
        }

        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.PauseDays.Should().Be(60);
        signal.BackOn.Should().Be(Anchor.AddDays(-3));
        signal.MessagesSinceCount.Should().Be(5);
        signal.Strength.Should().Be(0);
    }

    [Theory]
    [InlineData(14, true)]
    [InlineData(15, false)]
    public void Returned_CountsOnlyAReturnWithinFourteenDays(int backDaysAgo, bool fires)
    {
        (SignalOf<ReturnedSignal>("daria", ReturnedChat("daria", 90, backDaysAgo)) is not null).Should().Be(fires);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    [InlineData(1, false)]
    public void Returned_NeedsThreeMessagesSinceTheReturn(int backMessages, bool fires)
    {
        var signal = SignalOf<ReturnedSignal>("daria", ReturnedChat("daria", 90, backMessages: backMessages));

        (signal is not null).Should().Be(fires);
        if (fires)
            signal!.MessagesSinceCount.Should().Be(backMessages);
    }

    [Theory]
    [InlineData(80, true)]
    [InlineData(79, false)]
    public void Returned_PauseMustAlsoReachFourMedianGaps(int pauseDays, bool fires)
    {
        (SignalOf<ReturnedSignal>("rare", ReturnedChat("rare", pauseDays, earlierGapDays: 20)) is not null).Should().Be(fires);
    }

    [Theory]
    [InlineData(80, true)]
    [InlineData(79, false)]
    public void Returned_MedianOfAnEvenCountOfGaps_IsTheMeanOfTheMiddleTwo(int pauseDays, bool fires)
    {
        var backOn = Anchor.AddDays(-3);
        var lastBefore = backOn.AddDays(-pauseDays);
        var chat = Summaries.FromDays("even", [On(lastBefore.AddDays(-40), 5), On(lastBefore.AddDays(-30), 5), On(lastBefore, 5), On(backOn, 5)]);

        (SignalOf<ReturnedSignal>("even", chat) is not null).Should().Be(fires);
    }

    private static ChatSummary[] Established(int count) =>
    [
        .. Enumerable.Range(0, count)
            .Select(i => Summaries.FromDays($"old{i}", [On(Anchor.AddDays(-1000)), On(Anchor.AddDays(-5), 100 + i)])),
    ];

    private static ChatSummary NewChat(string id, int ageDays, int windowMessages) =>
        Summaries.FromDays(id, [On(Anchor.AddDays(-ageDays)), On(Anchor.AddDays(-1), windowMessages)]);

    [Theory]
    [InlineData(9, true)]
    [InlineData(10, false)]
    public void Newcomer_MustBeInTheScopesTopTen(int busierChats, bool fires)
    {
        var signal = SignalOf<NewcomerSignal>("katya", [.. Established(busierChats), NewChat("katya", 100, 99)]);

        if (!fires)
        {
            signal.Should().BeNull();
            return;
        }

        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.Rank.Should().Be(10);
        signal.FirstDay.Should().Be(Anchor.AddDays(-100));
        signal.Strength.Should().Be(0);
    }

    [Theory]
    [InlineData(180, true)]
    [InlineData(181, false)]
    public void Newcomer_FirstMessageWithinHalfAYear(int ageDays, bool fires)
    {
        (SignalOf<NewcomerSignal>("katya", NewChat("katya", ageDays, 99)) is not null).Should().Be(fires);
    }

    [Fact]
    public void NonHumanChats_GetNoSignal_AndDoNotPushANewcomerDownTheRanking()
    {
        // Arrange
        var result = new GlobalAnalysisResult([AnchorChat, .. Established(10), NewChat("katya", 100, 99)]);

        // Act
        var signals = ChatSignals.Detect(result, isNonHuman: chat => chat.DialogId == "old9");

        // Assert
        using var _ = new AssertionScope();
        signals.Should().NotContain(signal => signal.Chat.DialogId == "old9");
        signals.OfType<NewcomerSignal>().Single(signal => signal.Chat.DialogId == "katya").Rank.Should().Be(10);
    }

    [Fact]
    public void StaleChats_GetNoSignal_ButKeepTheirPlaceInTheRanking()
    {
        // Arrange
        var result = new GlobalAnalysisResult([AnchorChat, .. Established(8), NewChat("stale", 50, 500), NewChat("katya", 100, 99)]);

        // Act
        var signals = ChatSignals.Detect(result, isStale: chat => chat.DialogId == "stale");

        // Assert
        using var _ = new AssertionScope();
        signals.Should().NotContain(signal => signal.Chat.DialogId == "stale");
        signals.OfType<NewcomerSignal>().Single(signal => signal.Chat.DialogId == "katya").Rank.Should().Be(10);
    }

    // A run ending the given days before the anchor, after an earlier run that ended ten days before it started.
    private static ChatSummary StreakChat(string id, int days, int earlierRunDays, int endDaysAgo = 0)
    {
        var start = Anchor.AddDays(-endDaysAgo - days + 1);
        var earlierEnd = start.AddDays(-10);
        return Summaries.FromDays(id, [.. Run(earlierEnd.AddDays(-earlierRunDays + 1), earlierRunDays), .. Run(start, days)]);
    }

    [Theory]
    [InlineData(14, true)]
    [InlineData(13, false)]
    public void Streak_FiresFromFourteenDays(int days, bool fires)
    {
        var signal = SignalOf<StreakSignal>("katya", StreakChat("katya", days, earlierRunDays: 20));

        if (!fires)
        {
            signal.Should().BeNull();
            return;
        }

        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.Days.Should().Be(14);
        signal.LongestSince.Should().Be(Anchor.AddDays(-23));
        signal.Strength.Should().Be(0);
    }

    [Theory]
    [InlineData(7, 6, true)]
    [InlineData(7, 8, false)]
    [InlineData(6, 0, false)]
    public void Streak_ShorterRun_FiresOnlyAsTheChatsRecordOfAWeek(int days, int earlierRunDays, bool fires)
    {
        var signal = SignalOf<StreakSignal>("katya", StreakChat("katya", days, earlierRunDays));

        if (!fires)
        {
            signal.Should().BeNull();
            return;
        }

        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.LongestSince.Should().BeNull();
        signal.Strength.Should().BeApproximately(1 - 1 / 1.5, Precision);
    }

    [Fact]
    public void Streak_TyingTheRecord_IsTheLongestSinceTheTiedRun()
    {
        var signal = SignalOf<StreakSignal>("katya", StreakChat("katya", 7, earlierRunDays: 7));

        signal.Should().NotBeNull();
        signal!.LongestSince.Should().Be(Anchor.AddDays(-16));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Streak_MustEndOnTheAnchorOrTheDayBefore(int endDaysAgo, bool fires)
    {
        (SignalOf<StreakSignal>("katya", StreakChat("katya", 14, 0, endDaysAgo)) is not null).Should().Be(fires);
    }

    private static ChatSummary MilestoneChat(string id, int crossedDaysAgo, int lastMessages = 10) =>
        Summaries.FromDays(id, [On(Anchor.AddDays(-400), 990), On(Anchor.AddDays(-crossedDaysAgo), lastMessages)]);

    [Theory]
    [InlineData(29, 10, true)]
    [InlineData(30, 10, false)]
    [InlineData(5, 9, false)]
    public void Milestone_FiresForAThousandCrossedWithinThirtyDays(int crossedDaysAgo, int lastMessages, bool fires)
    {
        var signal = SignalOf<MilestoneSignal>("katya", MilestoneChat("katya", crossedDaysAgo, lastMessages));

        if (!fires)
        {
            signal.Should().BeNull();
            return;
        }

        using var _ = new AssertionScope();
        signal.Should().NotBeNull();
        signal!.Milestone.Should().Be(1000);
        signal.CrossedOn.Should().Be(Anchor.AddDays(-29));
        signal.Strength.Should().BeApproximately(1 - 1 / 1.1, Precision);
    }

    [Fact]
    public void Anchor_IsTheScopesLastActiveDay_NotTheClock()
    {
        // Arrange
        var anchor = new DateTime(2019, 5, 1);
        var chats = new[]
        {
            Summaries.FromDays("anchor", [On(anchor, 10)]),
            Summaries.FromDays("vadym", Run(anchor.AddDays(-20 - 89), 90, perDay: 10)),
        };

        // Act
        var signals = ChatSignals.Detect(new GlobalAnalysisResult(chats));
        var reordered = ChatSignals.Detect(new GlobalAnalysisResult([.. Enumerable.Reverse(chats)]));

        // Assert
        using var _ = new AssertionScope();
        signals.OfType<QuietSignal>().Single().QuietDays.Should().Be(20);
        reordered.Should().Equal(signals);
    }

    [Fact]
    public void EmptyScope_HasNoSignals()
    {
        ChatSignals.Detect(new GlobalAnalysisResult([])).Should().BeEmpty();
    }

    [Fact]
    public void ChatWithoutMessages_HasNoSignals()
    {
        var result = new GlobalAnalysisResult([AnchorChat, Summaries.FromDays("empty", [])], new GlobalStatisticsOptions { MinMessagesPerChat = 0 });

        ChatSignals.Detect(result).Should().NotContain(signal => signal.Chat.DialogId == "empty");
    }

    [Fact]
    public void ChatBelowTheRankingFloor_HasNoSignals()
    {
        var result = new GlobalAnalysisResult(
            [AnchorChat, DailyThenQuiet("vadym", quietDays: 20, perDay: 10)],
            new GlobalStatisticsOptions { MinMessagesPerChat = 1000 });

        ChatSignals.Detect(result).Should().BeEmpty();
    }

    [Fact]
    public void SingleActiveDay_GivesNoSignalThatNeedsAHistory()
    {
        var signals = SignalsOf("once", Summaries.FromDays("once", [On(Anchor.AddDays(-30), 40)]));

        signals.Select(signal => signal.Kind).Should().Equal(ChatSignalKind.Newcomer);
    }

    [Fact]
    public void Strength_GrowsWithTheDeviation_AndStaysBelowOne()
    {
        var strengths = new[] { 20, 40, 80 }
            .Select(quietDays => SignalOf<QuietSignal>("sonya", RareButRegular("sonya", quietDays))!.Strength)
            .ToList();

        using var _ = new AssertionScope();
        strengths.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        strengths.Should().AllSatisfy(strength => strength.Should().BeInRange(0, 1).And.BeLessThan(1));
    }

    [Fact]
    public void EveryKind_AtMostOncePerChat_WithStrengthInRange()
    {
        // Arrange
        ChatSummary[] scope =
        [
            RareButRegular("sonya", 42),
            FrequentThenQuiet("vadym", 21, 3),
            CoolingChat("trofym", 20),
            RecordSeptember("busy", 80),
            ReturnedChat("daria", 180),
            NewChat("new", 60, 300),
            StreakChat("streak", 30, 10),
            MilestoneChat("milestone", 3),
            FadedLongAgo("ivan", 100),
        ];

        // Act
        var signals = Detect(scope);

        // Assert
        using var _ = new AssertionScope();
        signals.Select(signal => signal.Kind).Distinct().Should().HaveCount(Enum.GetValues<ChatSignalKind>().Length);
        signals.GroupBy(signal => (signal.Chat.DialogId, signal.Kind)).Should().OnlyContain(group => group.Count() == 1);
        signals.Should().OnlyContain(signal => signal.Strength >= 0 && signal.Strength < 1);
    }
}
