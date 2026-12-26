using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Takeaways;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Takeaways.KeyTakeawaysCorpus;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Takeaways;

public sealed class KeyTakeawaysTests
{
    [Fact]
    public void FullHistory_ListsTakeawaysInReadingOrder()
    {
        // Arrange — 12 sessions 120 days apart: 2022 ×3, 2023 ×4, 2024 ×3, 2025 ×2.
        var messages = Sessions(new DateTime(2022, 1, 10, 12, 0, 0), TimeSpan.FromDays(120), AlternatingRoles(12));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.Select(takeaway => takeaway.GetType()).Should().Equal(
            typeof(VolumeTakeaway), typeof(ConversationTakeaway), typeof(RhythmTakeaway), typeof(YearChangeTakeaway));
    }

    [Fact]
    public void SingleMessage_HasNoTakeaways()
    {
        // Arrange
        var messages = Run(Start, FourHours, ("a", 1));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.Should().BeEmpty();
    }

    [Theory]
    [InlineData(199, false)]
    [InlineData(200, true)]
    public void MessagesFloor_GatesTheWholeList(int messagesCount, bool expectTakeaways)
    {
        // Arrange — four-hour steps keep both corpora past the 30-day floor.
        var messages = Run(Start, FourHours, ("a", messagesCount - 80), ("b", 80));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.Any().Should().Be(expectTakeaways);
    }

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    public void HistoryDaysFloor_GatesTheWholeList(int historyDays, bool expectTakeaways)
    {
        // Arrange — 199 messages inside the first day, the last one on the history's final day.
        var messages = Run(Start.Date, TimeSpan.FromMinutes(1), ("a", 100), ("b", 99));
        messages.Add(Message("last", "b", Start.Date.AddDays(historyDays - 1)));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.Any().Should().Be(expectTakeaways);
    }

    [Fact]
    public void SingleAuthor_KeepsOnlyTheTakeawaysThatNeedNoComparison()
    {
        // Arrange
        var messages = Run(Start, FourHours, ("a", 200));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.Should().ContainSingle().Which.Should().BeOfType<RhythmTakeaway>();
    }

    [Theory]
    [InlineData(100, DifferenceDegree.Negligible)]
    [InlineData(103, DifferenceDegree.Negligible)]
    [InlineData(104, DifferenceDegree.Slight)]
    [InlineData(109, DifferenceDegree.Slight)]
    [InlineData(110, DifferenceDegree.Marked)]
    public void Volume_MessageShare_IsGradedByTheLeadOverAnEvenSplit(int leaderMessages, DifferenceDegree expected)
    {
        // Arrange — of 200 messages, so the leader's share is leaderMessages / 2 percent.
        var messages = Run(Start, FourHours, ("b", leaderMessages), ("a", 200 - leaderMessages));

        // Act
        var volume = Takeaways(messages).OfType<VolumeTakeaway>().Single();

        // Assert
        volume.Messages.LeaderShare.Should().BeApproximately(leaderMessages / 2.0, 1e-9);
        volume.Messages.OtherShare.Should().BeApproximately(100 - leaderMessages / 2.0, 1e-9);
        volume.Messages.Degree.Should().Be(expected);
        if (leaderMessages > 100)
            (volume.Messages.LeaderId, volume.Messages.OtherId).Should().Be(("b", "a"));
    }

    [Fact]
    public void Volume_LongerWriter_NeedNotBeTheMoreFrequentOne()
    {
        // Arrange — a: 60 × 40 chars = 2 400; b: 140 × 10 chars = 1 400.
        var messages = Run(Start, FourHours, ("a", 60), ("b", 140));
        SetText(messages, "a", length: 40);
        SetText(messages, "b", length: 10);

        // Act
        var volume = Takeaways(messages).OfType<VolumeTakeaway>().Single();

        // Assert
        volume.Messages.LeaderId.Should().Be("b");
        volume.Messages.LeaderShare.Should().BeApproximately(70, 1e-9);
        volume.Messages.Degree.Should().Be(DifferenceDegree.Marked);

        var length = volume.MessageLength!;
        length.LeaderId.Should().Be("a");
        length.LeaderMeanLength.Should().Be(40);
        length.OtherMeanLength.Should().Be(10);
        length.Ratio.Should().Be(4);
        length.LeaderTextShare.Should().BeApproximately(100.0 * 2400 / 3800, 1e-9);
        length.Degree.Should().Be(DifferenceDegree.Marked);
    }

    [Theory]
    [InlineData(21, DifferenceDegree.Negligible)]
    [InlineData(23, DifferenceDegree.Marked)]
    public void Volume_MessageLength_IsGradedByTheRatio(int longerLength, DifferenceDegree expected)
    {
        // Arrange — against 20 chars: 1.05× and 1.15×, either side of 1.1×.
        var messages = Run(Start, FourHours, ("a", 100), ("b", 100));
        SetText(messages, "a", length: 20);
        SetText(messages, "b", longerLength);

        // Act
        var length = Takeaways(messages).OfType<VolumeTakeaway>().Single().MessageLength!;

        // Assert
        length.LeaderId.Should().Be("b");
        length.Degree.Should().Be(expected);
    }

    [Fact]
    public void Volume_ParticipantWithoutText_HasNoLengthComparison()
    {
        // Arrange
        var messages = Run(Start, FourHours, ("a", 100), ("b", 100));
        foreach (var message in messages.Where(message => message.FromId == "b"))
            message.Text = null;

        // Act
        var volume = Takeaways(messages).OfType<VolumeTakeaway>().Single();

        // Assert
        volume.MessageLength.Should().BeNull();
    }

    [Fact]
    public void Conversation_NamesWhoStartsAndWhoEnds_OverTheSameTransitions()
    {
        // Arrange — 10 transitions: a revives 7, b revives 3; b has the last word in 6, a in 4.
        var messages = Sessions(Start, TimeSpan.FromDays(4),
            ("a", "b"), ("a", "b"), ("a", "b"), ("a", "b"), ("a", "b"), ("a", "b"),
            ("a", "a"), ("a", "a"), ("b", "a"), ("b", "a"), ("b", "a"));

        // Act
        var conversation = Takeaways(messages).OfType<ConversationTakeaway>().Single();

        // Assert
        conversation.PausesCount.Should().Be(10);
        conversation.Starts.Should().Be(new ShareLead("a", "b", 70, DifferenceDegree.Marked));
        conversation.Ends.Should().Be(new ShareLead("b", "a", 60, DifferenceDegree.Marked));
    }

    [Theory]
    [InlineData(10, false)]
    [InlineData(11, true)]
    public void Conversation_NeedsEnoughTransitions(int sessionsCount, bool expectTakeaway)
    {
        // Arrange — N sessions make N − 1 transitions; four-day spacing keeps both corpora past the 30-day floor.
        var messages = Sessions(Start, TimeSpan.FromDays(4), AlternatingRoles(sessionsCount));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.OfType<VolumeTakeaway>().Should().ContainSingle();
        takeaways.OfType<ConversationTakeaway>().Any().Should().Be(expectTakeaway);
    }

    [Fact]
    public void BotChat_HasNoConversationTakeaway()
    {
        // Arrange
        var messages = Sessions(Start, TimeSpan.FromDays(4), AlternatingRoles(12));
        List<User> userAndBot = [TwoUsers[0], new() { Id = "b", FirstName = "Bot", IsBot = true }];

        // Act
        var takeaways = Takeaways(messages, users: userAndBot);

        // Assert
        takeaways.OfType<VolumeTakeaway>().Should().ContainSingle();
        takeaways.OfType<ConversationTakeaway>().Should().BeEmpty();
    }

    [Fact]
    public void Rhythm_ReportsBusiestSlotActiveDaysAndLongestSilence()
    {
        // Arrange — Monday 1 Jan at 23:00 (120), Tuesday 2 Jan at 10:00 (40), Saturday 10 Feb at 10:00 (40).
        var halfMinute = TimeSpan.FromSeconds(30);
        var messages = Run(new DateTime(2024, 1, 1, 23, 0, 0), halfMinute, ("a", 60), ("b", 60));
        messages.AddRange(Run(new DateTime(2024, 1, 2, 10, 0, 0), halfMinute, ("a", 40)));
        messages.AddRange(Run(new DateTime(2024, 2, 10, 10, 0, 0), halfMinute, ("b", 40)));

        // Act
        var rhythm = Takeaways(messages).OfType<RhythmTakeaway>().Single();

        // Assert
        rhythm.Should().Be(new RhythmTakeaway(
            DayOfWeek.Monday,
            BusiestHour: 23,
            DaysWithMessages: 3,
            HistoryDays: 41,
            LongestSilence: new TimePeriod(new DateTime(2024, 1, 3), new DateTime(2024, 2, 9)),
            LastMessageDay: new DateOnly(2024, 2, 10)));
        rhythm.LongestSilence!.PeriodDuration.Should().Be(38);
    }

    [Fact]
    public void Rhythm_WithoutASilentDay_HasNoLongestSilence()
    {
        // Arrange
        var messages = Run(Start, FourHours, ("a", 100), ("b", 100));

        // Act
        var rhythm = Takeaways(messages).OfType<RhythmTakeaway>().Single();

        // Assert
        rhythm.DaysWithMessages.Should().Be(rhythm.HistoryDays);
        rhythm.LongestSilence.Should().BeNull();
    }

    [Fact]
    public void YearChange_LatestYearAheadOfThePrevious_IsComparedWithIt()
    {
        // Arrange
        var messages = Years((2022, 50), (2023, 100), (2024, 250));

        // Act
        var change = Takeaways(messages).OfType<YearChangeTakeaway>().Single();

        // Assert
        change.Should().Be(new YearChangeTakeaway(2024, 250, 2023, 100, IsLatestYear: true, DifferenceDegree.Marked));
        change.IsBusier.Should().BeTrue();
        change.Ratio.Should().Be(2.5);
    }

    [Fact]
    public void YearChange_LatestYearBehindThePrevious_FallsBackToTheLastTwoCompleteYears()
    {
        // Arrange
        var messages = Years((2021, 50), (2022, 200), (2023, 100), (2024, 30));

        // Act
        var change = Takeaways(messages).OfType<YearChangeTakeaway>().Single();

        // Assert
        change.Should().Be(new YearChangeTakeaway(2023, 100, 2022, 200, IsLatestYear: false, DifferenceDegree.Marked));
        change.IsBusier.Should().BeFalse();
        change.Ratio.Should().Be(2);
    }

    [Theory]
    [InlineData(215, DifferenceDegree.Negligible)]
    [InlineData(225, DifferenceDegree.Marked)]
    public void YearChange_IsGradedByTheRatio(int latestYearMessages, DifferenceDegree expected)
    {
        // Arrange — against 200 messages: 1.075× and 1.125×, either side of 1.1×.
        var messages = Years((2022, 50), (2023, 200), (2024, latestYearMessages));

        // Act
        var change = Takeaways(messages).OfType<YearChangeTakeaway>().Single();

        // Assert
        change.Degree.Should().Be(expected);
    }

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public void YearChange_NeedsEnoughMessagesInTheTwoComparedYears(int latestYearMessages, bool expectTakeaway)
    {
        // Arrange — 2024 against 40 in 2023: 99 and 100 together; the opening 2022 only lifts the chat past its floors.
        var messages = Years((2022, 150), (2023, 40), (2024, latestYearMessages));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.OfType<RhythmTakeaway>().Should().ContainSingle();
        takeaways.OfType<YearChangeTakeaway>().Any().Should().Be(expectTakeaway);
    }

    [Fact]
    public void YearChange_FallbackToTheLastTwoCompleteYears_NeedsEnoughMessagesToo()
    {
        // Arrange — 2024 trails 2023, and 2023 with 2022 hold only 50 messages between them.
        var messages = Years((2021, 200), (2022, 30), (2023, 20), (2024, 10));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.OfType<YearChangeTakeaway>().Should().BeEmpty();
    }

    [Fact]
    public void YearChange_HistoryWithinOneYear_IsOmitted()
    {
        // Arrange
        var messages = Run(Start, FourHours, ("a", 120), ("b", 80));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.Should().NotBeEmpty();
        takeaways.OfType<YearChangeTakeaway>().Should().BeEmpty();
    }

    [Fact]
    public void YearChange_BaselineIsTheHistoryFirstYear_IsOmitted()
    {
        // Arrange — 2023 opens the history, so it is not a whole year to measure 2024 against.
        var messages = Years((2023, 100), (2024, 250));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.OfType<YearChangeTakeaway>().Should().BeEmpty();
    }

    [Fact]
    public void YearChange_LatestYearBehind_WithoutTwoCompleteYears_IsOmitted()
    {
        // Arrange — 2023 is the only complete year.
        var messages = Years((2022, 50), (2023, 200), (2024, 30));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.OfType<YearChangeTakeaway>().Should().BeEmpty();
    }

    [Fact]
    public void YearChange_SilentPreviousYear_IsOmitted()
    {
        // Arrange — 2023 has no messages at all, so there is nothing to scale 2024 against.
        var messages = Years((2021, 100), (2022, 100), (2024, 250));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.OfType<YearChangeTakeaway>().Should().BeEmpty();
    }

    [Fact]
    public void YearChange_SilentBaselineYear_IsOmitted()
    {
        // Arrange — 2024 trails 2023, and 2022, the year the fallback would measure 2023 against, is silent.
        var messages = Years((2020, 50), (2021, 100), (2023, 200), (2024, 30));

        // Act
        var takeaways = Takeaways(messages);

        // Assert
        takeaways.OfType<YearChangeTakeaway>().Should().BeEmpty();
    }

    private static IReadOnlyList<Takeaway> Takeaways(List<Message> messages, List<User>? users = null) =>
        new KeyTakeaways(Analyses.PrivateChat("d", "Dialog", messages, users ?? TwoUsers)).Items;

    private static List<Message> Sessions(
        DateTime start, TimeSpan spacing, params (string Starter, string Closer)[] sessions)
    {
        const int messagesPerSession = 20;
        var messages = new List<Message>();

        for (int session = 0; session < sessions.Length; session++)
        {
            var sessionStart = start + spacing * session;
            for (int i = 0; i < messagesPerSession; i++)
            {
                string fromId = i == 0 ? sessions[session].Starter
                    : i == messagesPerSession - 1 ? sessions[session].Closer
                    : i % 2 == 0 ? "a" : "b";
                messages.Add(Message(string.Create(CultureInfo.InvariantCulture, $"s{session}-{i}"), fromId, sessionStart.AddMinutes(i)));
            }
        }

        return messages;
    }

    private static (string Starter, string Closer)[] AlternatingRoles(int sessionsCount) =>
        Enumerable.Range(0, sessionsCount)
            .Select(session => session % 2 == 0 ? ("a", "b") : ("b", "a"))
            .ToArray();

    private static List<Message> Years(params (int Year, int Count)[] years)
    {
        var messages = new List<Message>();

        foreach (var (year, count) in years)
        {
            var date = new DateTime(year, 3, 1, 0, 0, 0);
            for (int i = 0; i < count; i++)
                messages.Add(Message(string.Create(CultureInfo.InvariantCulture, $"{year}-{i}"), i % 2 == 0 ? "a" : "b", date.AddHours(i)));
        }

        return messages;
    }

    private static void SetText(List<Message> messages, string fromId, int length)
    {
        foreach (var message in messages.Where(message => message.FromId == fromId))
            message.Text = new string('x', length);
    }
}
