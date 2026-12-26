using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Takeaways;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class TakeawayWriterTests : IDisposable
{
    private const string Pat = TestPeople.PartnerId;
    private const string Owner = TestPeople.OwnerId;
    private const string Oleksa = "1001";
    private const string Yuriy = "1002";
    private const string Ihor = "1003";
    private const string NamelessMember = TestPeople.NamelessMemberId;

    private static readonly DateOnly Today = new(2026, 10, 14);
    private static readonly ShownPeriod AllTime = ShownPeriod.AllTimeAsOf(Today);

    private static readonly Dictionary<string, string> Names = new()
    {
        [Pat] = "Pat",
        [Owner] = "Арина Тополя",
        [Oleksa] = "Олекса Тестовий",
        [Yuriy] = "Yuri Sample",
        [Ihor] = "Игорь Тестов",
        [NamelessMember] = NamelessMember,
    };

    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Fact]
    public void Volume_NamesWhoWritesMoreOften_AndWhoWritesLonger()
    {
        // Arrange
        var volume = new VolumeTakeaway(
            new ShareLead(Pat, Owner, 55.5, DifferenceDegree.Marked),
            new LengthLead(Owner, 118.33, 48.48, 65.8, DifferenceDegree.Marked));

        // Act
        var sentence = Write(volume);

        // Assert
        sentence.Text.Should().Be(
            "Pat writes more often: 55.50% of messages. " +
            "Арина Тополя writes 2.44× longer (118.33 vs 48.48 chars) and accounts for 65.80% of the text.");
    }

    [Fact]
    public void Volume_KeepsNamesAndNumbersAsTheirOwnFragments()
    {
        // Arrange
        var volume = new VolumeTakeaway(
            new ShareLead(Pat, Owner, 55.5, DifferenceDegree.Marked),
            new LengthLead(Owner, 118.33, 48.48, 65.8, DifferenceDegree.Marked));

        // Act
        var sentence = Write(volume);

        // Assert
        sentence.Takeaway.Should().BeSameAs(volume);
        sentence.Fragments.Where(fragment => fragment.Kind == SentenceFragmentKind.Subject)
            .Select(fragment => (fragment.Text, fragment.SubjectKey))
            .Should().Equal(("Pat", Pat), ("Арина Тополя", Owner));
        sentence.Fragments.Where(fragment => fragment.Kind == SentenceFragmentKind.Emphasis)
            .Select(fragment => fragment.Text)
            .Should().Equal("55.50%", "2.44× longer", "65.80%");
        sentence.Fragments.Where(fragment => fragment.Kind != SentenceFragmentKind.Subject)
            .Should().OnlyContain(fragment => fragment.SubjectKey == null);
    }

    [Fact]
    public void Volume_SlightLead_SaysSlightly_AndWithoutTextOnOneSideStopsThere()
    {
        // Arrange
        var volume = new VolumeTakeaway(new ShareLead(Pat, Owner, 53.1, DifferenceDegree.Slight), MessageLength: null);

        // Act
        var sentence = Write(volume);

        // Assert
        sentence.Text.Should().Be("Pat writes slightly more often: 53.10% of messages.");
    }

    [Fact]
    public void Volume_NegligibleDifferences_ReadAsEqual()
    {
        // Arrange
        var volume = new VolumeTakeaway(
            new ShareLead(Pat, Owner, 50.4, DifferenceDegree.Negligible),
            new LengthLead(Owner, 50.2, 48.4, 51, DifferenceDegree.Negligible));

        // Act
        var sentence = Write(volume);

        // Assert
        sentence.Text.Should().Be(
            "Pat and Арина Тополя write about equally often (50.40% and 49.60% of messages). " +
            "Both write messages of about the same length (50.20 vs 48.40 chars).");
    }

    [Fact]
    public void Volume_SameParticipantLeadsBoth_SaysAlso()
    {
        // Arrange
        var volume = new VolumeTakeaway(
            new ShareLead(Pat, Owner, 70, DifferenceDegree.Marked),
            new LengthLead(Pat, 60, 40, 80, DifferenceDegree.Marked));

        // Act
        var sentence = Write(volume);

        // Assert
        sentence.Text.Should().Be(
            "Pat writes more often: 70.00% of messages. " +
            "Pat also writes 1.50× longer (60.00 vs 40.00 chars) and accounts for 80.00% of the text.");
    }

    [Fact]
    public void Volume_LongerWriterWithTheSmallerShareOfText_IsContrasted()
    {
        // Arrange
        var volume = new VolumeTakeaway(
            new ShareLead(Pat, Owner, 75, DifferenceDegree.Marked),
            new LengthLead(Owner, 60, 40, 33.3, DifferenceDegree.Marked));

        // Act
        var sentence = Write(volume);

        // Assert
        sentence.Text.Should().Be(
            "Pat writes more often: 75.00% of messages. " +
            "Арина Тополя writes 1.50× longer (60.00 vs 40.00 chars) but accounts for 33.30% of the text.");
    }

    [Fact]
    public void Conversation_NamesWhoOpensSessions_AndWhoHasTheLastWordBeforeAPause()
    {
        // Arrange
        var conversation = new ConversationTakeaway(
            Starts: new ShareLead(Pat, Owner, 52.3, DifferenceDegree.Slight),
            Ends: new ShareLead(Owner, Pat, 56.9, DifferenceDegree.Marked),
            PausesCount: 3390);

        // Act
        var sentence = Write(conversation);

        // Assert
        sentence.Text.Should().Be(
            "Pat opens sessions slightly more often (52.30%). " +
            "Арина Тополя more often has the last word before a pause: 56.90% of 3,390 pauses.");
    }

    [Fact]
    public void Conversation_HintNamesTheSessionPause_AndTheInitiativeSilence()
    {
        // Arrange
        var conversation = new ConversationTakeaway(
            Starts: new ShareLead(Pat, Owner, 52.3, DifferenceDegree.Slight),
            Ends: new ShareLead(Owner, Pat, 56.9, DifferenceDegree.Marked),
            PausesCount: 3390);
        var configuration = new StatisticsConfiguration
        {
            SessionPauseThreshold = TimeSpan.FromMinutes(30),
            InitiativeGapThreshold = TimeSpan.FromHours(8),
        };

        // Act
        var sentence = TakeawayWriter.Write(conversation, memberId => Names[memberId], AllTime, configuration);

        // Assert
        sentence.Hint.Should().Be(
            "A session starts after a pause of at least 30 min. Initiative counts only the first messages after 8 h of silence, " +
            "so its share differs from this one on purpose.");
    }

    [Fact]
    public void Volume_HasNoHint() =>
        Write(new VolumeTakeaway(new ShareLead(Pat, Owner, 55.5, DifferenceDegree.Marked), MessageLength: null))
            .Hint.Should().BeNull();

    [Fact]
    public void Conversation_NegligibleDifferences_ReadAsEqual()
    {
        // Arrange
        var conversation = new ConversationTakeaway(
            Starts: new ShareLead(Pat, Owner, 50.4, DifferenceDegree.Negligible),
            Ends: new ShareLead(Owner, Pat, 51.2, DifferenceDegree.Negligible),
            PausesCount: 120);

        // Act
        var sentence = Write(conversation);

        // Assert
        sentence.Text.Should().Be(
            "Pat and Арина Тополя open sessions about equally often (50.40% and 49.60%). " +
            "Арина Тополя and Pat have the last word before a pause about equally often: 51.20% and 48.80% of 120 pauses.");
    }

    [Fact]
    public void Conversation_SameParticipantLeadsBoth_SaysAlso()
    {
        // Arrange
        var conversation = new ConversationTakeaway(
            Starts: new ShareLead(Pat, Owner, 60, DifferenceDegree.Marked),
            Ends: new ShareLead(Pat, Owner, 53, DifferenceDegree.Slight),
            PausesCount: 40);

        // Act
        var sentence = Write(conversation);

        // Assert
        sentence.Text.Should().Be(
            "Pat opens sessions more often (60.00%). " +
            "Pat also slightly more often has the last word before a pause: 53.00% of 40 pauses.");
    }

    [Fact]
    public void Rhythm_ReportsBusiestSlot_ActiveDays_AndLongestSilence()
    {
        // Arrange
        var rhythm = new RhythmTakeaway(
            DayOfWeek.Monday,
            BusiestHour: 23,
            DaysWithMessages: 1534,
            HistoryDays: 3429,
            LongestSilence: new TimePeriod(new DateTime(2025, 4, 20), new DateTime(2025, 8, 1)),
            LastMessageDay: Today);

        // Act
        var sentence = Write(rhythm);

        // Assert
        sentence.Text.Should().Be(
            "Busiest on Mondays and at 23:00 – 00:00. " +
            "Messages on 1,534 of 3,429 days; the longest silence lasted 104 days (Apr\u00A0–\u2060\u00A0Aug\u00A02025).");
        sentence.Fragments.Where(fragment => fragment.Kind == SentenceFragmentKind.Emphasis)
            .Select(fragment => fragment.Text)
            .Should().Equal("Mondays", "23:00 – 00:00", "1,534", "104 days");
    }

    [Theory]
    [InlineData("2024-12-20", "2025-02-10", "53 days (Dec\u00A02024\u00A0–\u2060\u00A0Feb\u00A02025)")]
    [InlineData("2025-04-03", "2025-04-20", "18 days (Apr\u00A02025)")]
    [InlineData("2025-04-03", "2025-04-03", "1 day (Apr\u00A02025)")]
    public void Rhythm_SilenceRange_SaysTheYearOncePerYear_AndNeverBreaksAcrossLines(string start, string end, string expected)
    {
        // Arrange
        var silence = new TimePeriod(
            DateTime.Parse(start, CultureInfo.InvariantCulture), DateTime.Parse(end, CultureInfo.InvariantCulture));
        var rhythm = new RhythmTakeaway(DayOfWeek.Friday, 9, 200, 400, silence, Today);

        // Act
        var sentence = Write(rhythm);

        // Assert
        sentence.Text.Should().EndWith($"the longest silence lasted {expected}.");
    }

    [Fact]
    public void Rhythm_WithoutASilentDay_SaysEveryDayHadMessages()
    {
        // Arrange
        var rhythm = new RhythmTakeaway(
            DayOfWeek.Saturday, 9, DaysWithMessages: 41, HistoryDays: 41, LongestSilence: null, LastMessageDay: Today);

        // Act
        var sentence = Write(rhythm);

        // Assert
        sentence.Text.Should().Be("Busiest on Saturdays and at 09:00 – 10:00. Messages on all 41 days.");
    }

    [Theory]
    [InlineData("2025-10-15", "")]
    [InlineData("2025-10-14", " Last message 1 year ago.")]
    [InlineData("2022-01-10", " Last message 4 years ago.")]
    public void Rhythm_ChatSilentForAWholeYear_SaysHowLongAgoTheLastMessageWas(string lastMessageDay, string expectedEnding)
    {
        // Arrange — today is 14 October 2026.
        var rhythm = new RhythmTakeaway(
            DayOfWeek.Wednesday, 17, DaysWithMessages: 41, HistoryDays: 41, LongestSilence: null,
            DateOnly.Parse(lastMessageDay, CultureInfo.InvariantCulture));

        // Act
        var sentence = Write(rhythm);

        // Assert
        sentence.Text.Should().Be("Busiest on Wednesdays and at 17:00 – 18:00. Messages on all 41 days." + expectedEnding);
    }

    [Fact]
    public void Rhythm_YearsSinceTheLastMessage_AreANumberToEmphasize()
    {
        // Arrange
        var rhythm = new RhythmTakeaway(
            DayOfWeek.Wednesday, 17, DaysWithMessages: 41, HistoryDays: 41, LongestSilence: null, new DateOnly(2022, 1, 10));

        // Act
        var sentence = Write(rhythm);

        // Assert
        sentence.Fragments.Last(fragment => fragment.Kind == SentenceFragmentKind.Emphasis).Text.Should().Be("4 years");
    }

    [Theory]
    [InlineData(2026, 1583, 2025, 581, true, DifferenceDegree.Marked,
        "2026 is already 2.72× busier than 2025: 1,583 messages against 581.")]
    [InlineData(2026, 1583, 2025, 1500, true, DifferenceDegree.Negligible,
        "2026 is already about as busy as 2025: 1,583 messages against 1,500.")]
    [InlineData(2025, 1583, 2024, 581, false, DifferenceDegree.Marked,
        "2025 was 2.72× busier than 2024: 1,583 messages against 581.")]
    [InlineData(2025, 100, 2024, 200, false, DifferenceDegree.Marked,
        "2025 was 2.00× quieter than 2024: 100 messages against 200.")]
    [InlineData(2025, 100, 2024, 105, false, DifferenceDegree.Negligible,
        "2025 was about as busy as 2024: 100 messages against 105.")]
    public void YearChange_ComparesTheYearWithItsBaseline(
        int year, int messages, int baselineYear, int baselineMessages, bool isLatestYear, DifferenceDegree degree, string expected)
    {
        // Arrange
        var change = new YearChangeTakeaway(year, messages, baselineYear, baselineMessages, isLatestYear, degree);

        // Act
        var sentence = Write(change);

        // Assert
        sentence.Text.Should().Be(expected);
    }

    [Fact]
    public void YearChange_TheYearAnExportEndsIn_IsOver()
    {
        // Arrange
        var change = new YearChangeTakeaway(2021, 100, 2020, 30, IsLatestYear: true, DifferenceDegree.Marked);

        // Act
        var export = Write(change, ShownPeriod.AllTimeAsOf(new DateOnly(2021, 8, 15), historyGoesOn: false));
        var live = Write(change, ShownPeriod.AllTimeAsOf(new DateOnly(2021, 8, 15)));

        // Assert
        export.Text.Should().Be("2021 was 3.33× busier than 2020: 100 messages against 30.");
        live.Text.Should().Be("2021 is already 3.33× busier than 2020: 100 messages against 30.");
    }

    [Fact]
    public void YearChange_LatestYearOfAChatThatWentQuiet_IsOver()
    {
        // Arrange — today is 14 October 2026; the history ends in 2021.
        var change = new YearChangeTakeaway(2021, 148, 2020, 94, IsLatestYear: true, DifferenceDegree.Marked);

        // Act
        var sentence = Write(change);

        // Assert
        sentence.Text.Should().Be("2021 was 1.57× busier than 2020: 148 messages against 94.");
    }

    [Fact]
    public void YearChange_InAGroup_AddsHowManyMembersWroteInEachYear()
    {
        // Arrange
        var change = new YearChangeTakeaway(
            2025, 2415, 2024, 2842, IsLatestYear: false, DifferenceDegree.Marked, new YearAuthors(11, 15));

        // Act
        var sentence = Write(change);

        // Assert
        sentence.Text.Should().Be(
            "2025 was 1.18× quieter than 2024: 2,415 messages against 2,842, from 11 members against 15.");
    }

    [Theory]
    [InlineData(3, "2025 was 9.90× quieter than 2024: 30 messages against 297, from 3 members in each year.")]
    [InlineData(1, "2025 was 9.90× quieter than 2024: 30 messages against 297, from 1 member in each year.")]
    public void YearChange_InAGroup_SameNumberOfMembersInBothYears_IsSaidOnce(int members, string expected)
    {
        // Arrange
        var change = new YearChangeTakeaway(
            2025, 30, 2024, 297, IsLatestYear: false, DifferenceDegree.Marked, new YearAuthors(members, members));

        // Act
        var sentence = Write(change);

        // Assert
        sentence.Text.Should().Be(expected);
    }

    [Fact]
    public void YearChange_InAGroup_AgreesASingleMember()
    {
        // Arrange
        var change = new YearChangeTakeaway(
            2025, 100, 2024, 105, IsLatestYear: false, DifferenceDegree.Negligible, new YearAuthors(1, 2));

        // Act
        var sentence = Write(change);

        // Assert
        sentence.Text.Should().Be("2025 was about as busy as 2024: 100 messages against 105, from 1 member against 2.");
    }

    [Theory]
    [InlineData(Oleksa, 15.47, 5, 19, 1,
        "Олекса Тестовий writes the most: 15.47% of messages. Half of all messages come from 5 of 19 members; 1 member has never written.")]
    [InlineData(Ihor, 23.9, 3, 35, 10,
        "Игорь Тестов writes the most: 23.90% of messages. Half of all messages come from 3 of 35 members; 10 members have never written.")]
    [InlineData(NamelessMember, 30.98, 4, 36, 0,
        $"{NamelessMember} writes the most: 30.98% of messages. Half of all messages come from 4 of 36 authors.")]
    [InlineData(Yuriy, 34.02, 2, 5, null,
        "Yuri Sample writes the most: 34.02% of messages. Half of all messages come from 2 of 5 authors.")]
    public void GroupVolume_NamesTheLeader_AndHowFewCarryHalf_CallingThemAuthorsUnlessSomeNeverWrote(
        string leaderId, double leaderShare, int halfOfMessagesAuthors, int membersCount, int? silentMembers, string expected)
    {
        // Arrange
        var volume = new GroupVolumeTakeaway(leaderId, leaderShare, halfOfMessagesAuthors, membersCount, silentMembers);

        // Act
        var sentence = Write(volume);

        // Assert
        sentence.Text.Should().Be(expected);
    }

    [Theory]
    [InlineData(76.04, 6, null, "Yuri Sample writes the most: 76.04% of messages, more than all the others together.")]
    [InlineData(60.0, 10, 2,
        "Yuri Sample writes the most: 60.00% of messages, more than all the others together; 2 members have never written.")]
    [InlineData(50.0, 4, 0, "Yuri Sample writes the most: 50.00% of messages. Half of all messages come from 1 of 4 authors.")]
    public void GroupVolume_LeaderPastHalf_OutwritesAllTheOthers_InsteadOfCarryingHalfAlone(
        double leaderShare, int membersCount, int? silentMembers, string expected)
    {
        // Arrange
        var volume = new GroupVolumeTakeaway(Yuriy, leaderShare, HalfOfMessagesAuthorsCount: 1, membersCount, silentMembers);

        // Act
        var sentence = Write(volume);

        // Assert
        sentence.Text.Should().Be(expected);
        sentence.Fragments.Count(fragment => fragment.Kind == SentenceFragmentKind.Emphasis).Should().Be(leaderShare > 50 ? 1 : 2);
    }

    [Fact]
    public void GroupVolume_EmphasizesTheShareAndHowManyCarryHalf()
    {
        // Arrange
        var volume = new GroupVolumeTakeaway(Oleksa, 15.47, 5, 19, 1);

        // Act
        var sentence = Write(volume);

        // Assert
        sentence.Fragments.Where(fragment => fragment.Kind == SentenceFragmentKind.Emphasis)
            .Select(fragment => fragment.Text)
            .Should().Equal("15.47%", "5");
        sentence.Fragments.Single(fragment => fragment.Kind == SentenceFragmentKind.Subject).SubjectKey.Should().Be(Oleksa);
    }

    [Theory]
    [InlineData(182, 64, "Yuri Sample draws the most response: 182 reactions and 64 replies.")]
    [InlineData(0, 47, "Yuri Sample draws the most response: 47 replies.")]
    [InlineData(64, 0, "Yuri Sample draws the most response: 64 reactions.")]
    [InlineData(1, 1, "Yuri Sample draws the most response: 1 reaction and 1 reply.")]
    public void GroupResponse_CountsReactionsAndReplies_LeavingOutAZeroOne(int reactions, int replies, string expected)
    {
        // Arrange
        var response = new GroupResponseTakeaway(Yuriy, reactions, replies);

        // Act
        var sentence = Write(response);

        // Assert
        sentence.Text.Should().Be(expected);
    }

    [Fact]
    public void GroupRhythm_NamesTheLiveliestDay_InsteadOfTheDaysWithMessages()
    {
        // Arrange
        var rhythm = new GroupRhythmTakeaway(
            DayOfWeek.Wednesday,
            BusiestHour: 11,
            new LiveliestDay(new DateOnly(2023, 10, 31), AuthorsCount: 12),
            LongestSilence: new TimePeriod(new DateTime(2024, 12, 28), new DateTime(2025, 1, 5)),
            LastMessageDay: Today);

        // Act
        var sentence = Write(rhythm);

        // Assert
        sentence.Text.Should().Be(
            "Busiest on Wednesdays and at 11:00 – 12:00. The liveliest day, 10/31/2023, had 12 members writing; " +
            "the longest silence lasted 9 days (Dec\u00A02024\u00A0–\u2060\u00A0Jan\u00A02025).");
        sentence.Fragments.Where(fragment => fragment.Kind == SentenceFragmentKind.Emphasis)
            .Select(fragment => fragment.Text)
            .Should().Equal("Wednesdays", "11:00 – 12:00", "12", "9 days");
    }

    [Fact]
    public void GroupRhythm_WithoutALiveliestDay_KeepsTheSilence_AndTheYearsSinceTheLastMessage()
    {
        // Arrange
        var rhythm = new GroupRhythmTakeaway(
            DayOfWeek.Thursday, 18, LiveliestDay: null,
            new TimePeriod(new DateTime(2018, 11, 11), new DateTime(2019, 2, 26)), new DateOnly(2019, 9, 28));

        // Act
        var sentence = Write(rhythm);

        // Assert
        sentence.Text.Should().Be(
            "Busiest on Thursdays and at 18:00 – 19:00. " +
            "The longest silence lasted 108 days (Nov\u00A02018\u00A0–\u2060\u00A0Feb\u00A02019). Last message 7 years ago.");
    }

    [Theory]
    [InlineData(true, "Busiest on Fridays and at 09:00 – 10:00. The liveliest day, 04/05/2025, had 1 member writing.")]
    [InlineData(false, "Busiest on Fridays and at 09:00 – 10:00.")]
    public void GroupRhythm_WithoutASilentDay_EndsAfterTheLiveliestDay_OrTheBusiestSlot(bool hasLiveliestDay, string expected)
    {
        // Arrange
        var rhythm = new GroupRhythmTakeaway(
            DayOfWeek.Friday, 9,
            hasLiveliestDay ? new LiveliestDay(new DateOnly(2025, 4, 5), AuthorsCount: 1) : null,
            LongestSilence: null, Today);

        // Act
        var sentence = Write(rhythm);

        // Assert
        sentence.Text.Should().Be(expected);
    }

    [Fact]
    public void GroupRhythm_LiveliestDay_FollowsTheRegionalDateFormat()
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("uk-UA");
        var rhythm = new GroupRhythmTakeaway(
            DayOfWeek.Monday, 10, new LiveliestDay(new DateOnly(2024, 7, 8), AuthorsCount: 15), LongestSilence: null, Today);

        // Act
        var sentence = Write(rhythm);

        // Assert
        sentence.Text.Should().Contain("The liveliest day, 08.07.2024, had 15 members writing.");
    }

    [Fact]
    public void NamelessParticipant_IsCalledByTheId()
    {
        // Arrange
        var volume = new VolumeTakeaway(new ShareLead(Pat, Owner, 55.5, DifferenceDegree.Marked), MessageLength: null);

        // Act
        var sentence = TakeawayWriter.Write(volume, memberId => memberId, AllTime, new StatisticsConfiguration());

        // Assert
        sentence.Text.Should().Be($"{Pat} writes more often: 55.50% of messages.");
    }

    [Fact]
    public void Numbers_FollowTheRegionalFormat()
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        var volume = new VolumeTakeaway(new ShareLead(Pat, Owner, 55.5, DifferenceDegree.Marked), MessageLength: null);

        // Act
        var sentence = Write(volume);

        // Assert
        sentence.Text.Should().Be("Pat writes more often: 55,50% of messages.");
    }

    [Fact]
    public void GroupRhythm_InAPeriodThatEndedBeforeToday_SaysNothingOfTheTimeSince()
    {
        // Arrange
        var rhythm = new GroupRhythmTakeaway(
            DayOfWeek.Thursday, 18, LiveliestDay: null,
            new TimePeriod(new DateTime(2018, 11, 11), new DateTime(2018, 12, 2)), new DateOnly(2018, 12, 31));

        // Act
        var sentence = Write(rhythm, new ShownPeriod(AnalysisPeriod.OfYear(2018), Today));

        // Assert
        sentence.Text.Should().StartWith("Busiest on Thursdays and at 18:00 – 19:00. The longest silence lasted 22 days");
        sentence.Text.Should().NotContain("Last message");
    }

    [Fact]
    public void Rhythm_InAPeriodRunningToToday_StillCountsTheYearsSinceTheLastMessage()
    {
        // Arrange
        var rhythm = new RhythmTakeaway(
            DayOfWeek.Friday, 9, DaysWithMessages: 41, HistoryDays: 400, LongestSilence: null,
            LastMessageDay: new DateOnly(2025, 3, 1));

        // Act
        var sentence = Write(rhythm, new ShownPeriod(AnalysisPeriod.OfMonths(new DateOnly(2024, 1, 1), new DateOnly(2026, 10, 1)), Today));

        // Assert
        sentence.Text.Should().EndWith(" Last message 1 year ago.");
    }

    [Fact]
    public void GroupVolume_InAPeriodThatEndedBeforeToday_CountsItsAuthors_NotTodaysRoster()
    {
        // Arrange
        var volume = new GroupVolumeTakeaway(Oleksa, 15.47, 5, MembersCount: 19, SilentMembersCount: 3);

        // Act
        var sentence = Write(volume, new ShownPeriod(AnalysisPeriod.OfYear(2018), Today));

        // Assert
        sentence.Text.Should().Be(
            "Олекса Тестовий writes the most: 15.47% of messages. Half of all messages come from 5 of 16 authors.");
    }

    [Fact]
    public void GroupVolume_InAPeriodRunningToToday_SaysWhoHasNotWrittenInIt()
    {
        // Arrange
        var volume = new GroupVolumeTakeaway(Oleksa, 15.47, 5, MembersCount: 19, SilentMembersCount: 3);

        // Act
        var sentence = Write(volume, new ShownPeriod(AnalysisPeriod.LastTwelveMonths, Today));

        // Assert
        sentence.Text.Should().Be(
            "Олекса Тестовий writes the most: 15.47% of messages. Half of all messages come from 5 of 19 members; " +
            "3 members have not written in the last 12 months.");
    }

    private static TakeawaySentence Write(Takeaway takeaway) => Write(takeaway, AllTime);

    private static TakeawaySentence Write(Takeaway takeaway, ShownPeriod shown) =>
        TakeawayWriter.Write(takeaway, memberId => Names[memberId], shown, new StatisticsConfiguration());
}
