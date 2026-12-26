using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class SignalWriterTests : IDisposable
{
    private static readonly GlobalChatRef Petro = new() { DialogId = "1001", Name = "Петро" };
    private static readonly GlobalChatRef Nameless = new() { DialogId = TestPeople.NamelessMemberId, Name = "" };
    private static readonly GlobalChatRef Developers =
        new() { DialogId = TestPeople.GroupChatId, DialogKind = DialogKind.Group, Name = "Games! Games! Games!" };

    // A result without chats ranks none of them, so each goes by the name it was stored under.
    private static readonly GlobalChatNames StoredNames = new(Summaries.Result());

    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Fact]
    public void Quiet_AgainstTheLongTermRhythm_SaysHowOftenYouUsedToTalk()
    {
        // Arrange
        var quiet = new QuietSignal(Petro, 0.5, 42, QuietRule.LongTermRhythm, 4.63, 12.4);

        // Act
        var sentence = SignalWriter.Write(quiet, StoredNames);

        // Assert
        sentence.Text.Should().Be("Петро has been quiet for 42 days; we used to talk every 4.6 days on average.");
    }

    [Fact]
    public void Quiet_AgainstTheExpectedMessages_SaysWhatThePaceBeforeWouldHaveHeld()
    {
        // Arrange
        var quiet = new QuietSignal(Petro, 0.5, 21, QuietRule.ExpectedMessages, 9.1, 61.6);

        // Act
        var sentence = SignalWriter.Write(quiet, StoredNames);

        // Assert
        sentence.Text.Should().Be(
            "Петро has been quiet for 21 days; at the pace of the 3 months before, that is about 62 messages.");
    }

    [Fact]
    public void Quiet_WithADailyRhythm_SaysEveryDay()
    {
        // Arrange
        var quiet = new QuietSignal(Petro, 0.5, 14, QuietRule.LongTermRhythm, 1.02, 3);

        // Act
        var sentence = SignalWriter.Write(quiet, StoredNames);

        // Assert
        sentence.Text.Should().Be("Петро has been quiet for 14 days; we used to talk every day on average.");
    }

    [Fact]
    public void Cooling_ComparesTheMonthlyPaceWithTheUsualMonth()
    {
        // Arrange
        var cooling = new CoolingSignal(Petro, 0.4, 35, 11.8, 62.3);

        // Act
        var sentence = SignalWriter.Write(cooling, StoredNames);

        // Assert
        sentence.Text.Should().Be("Петро is cooling down: 35 messages in the last 3 months, about 12 a month against a usual 62.");
    }

    [Fact]
    public void Cooling_KeepsADecimalForATrickle()
    {
        // Arrange
        var cooling = new CoolingSignal(Petro, 0.9, 1, 0.34, 31);

        // Act
        var sentence = SignalWriter.Write(cooling, StoredNames);

        // Assert
        sentence.Text.Should().Be("Петро is cooling down: 1 message in the last 3 months, about 0.3 a month against a usual 31.");
    }

    [Fact]
    public void Busier_SinceAnEarlierMonth_NamesThatMonth()
    {
        // Arrange
        var busier = new BusierSignal(Petro, 0.4, new DateTime(2026, 9, 1), 168, new DateTime(2025, 11, 1));

        // Act
        var sentence = SignalWriter.Write(busier, StoredNames);

        // Assert
        sentence.Text.Should().Be("September was my busiest month with Петро since Nov 2025: 168 messages.");
    }

    [Fact]
    public void Busier_WithoutAnEarlierMonthAsBusy_IsTheBusiestEver()
    {
        // Arrange
        var busier = new BusierSignal(Petro, 0.4, new DateTime(2026, 9, 1), 168, Since: null);

        // Act
        var sentence = SignalWriter.Write(busier, StoredNames);

        // Assert
        sentence.Text.Should().Be("September was my busiest month ever with Петро: 168 messages.");
    }

    [Theory]
    [InlineData(183, 5, "Петро is back after 6 months of silence: 5 messages since 10/14/2026.")]
    [InlineData(45, 1, "Петро is back after 45 days of silence: 1 message since 10/14/2026.")]
    public void Returned_SaysThePauseInMonthsFromTwoMonths_AndAgreesTheCount(int pauseDays, int messages, string expected)
    {
        // Arrange
        var returned = new ReturnedSignal(Petro, 0.5, pauseDays, new DateTime(2026, 10, 14), messages);

        // Act
        var sentence = SignalWriter.Write(returned, StoredNames);

        // Assert
        sentence.Text.Should().Be(expected);
    }

    [Theory]
    [InlineData(1, "Петро started in May and is already my busiest chat of the last 3 months.")]
    [InlineData(3, "Петро started in May and is already my 3rd busiest chat of the last 3 months.")]
    public void Newcomer_SaysTheRank_ExceptForTheTop(int rank, string expected)
    {
        // Arrange
        var newcomer = new NewcomerSignal(Petro, 0.7, new DateTime(2026, 5, 20), rank);

        // Act
        var sentence = SignalWriter.Write(newcomer, StoredNames);

        // Assert
        sentence.Text.Should().Be(expected);
    }

    [Fact]
    public void Streak_WithAnEarlierRunAsLong_SaysSinceWhen()
    {
        // Arrange
        var streak = new StreakSignal(Petro, 0.3, 20, new DateTime(2024, 3, 10));

        // Act
        var sentence = SignalWriter.Write(streak, StoredNames);

        // Assert
        sentence.Text.Should().Be("20 days in a row with Петро — the longest streak since Mar 2024.");
    }

    [Fact]
    public void Streak_WithoutAnEarlierRunAsLong_IsTheLongestEver()
    {
        // Arrange
        var streak = new StreakSignal(Petro, 0.33, 13, LongestSince: null);

        // Act
        var sentence = SignalWriter.Write(streak, StoredNames);

        // Assert
        sentence.Text.Should().Be("13 days in a row with Петро — the longest ever.");
    }

    [Fact]
    public void Milestone_SaysTheRoundNumberAndTheDay()
    {
        // Arrange
        var milestone = new MilestoneSignal(Petro, 0.4, 8000, new DateTime(2026, 9, 19));

        // Act
        var sentence = SignalWriter.Write(milestone, StoredNames);

        // Assert
        sentence.Text.Should().Be("Петро passed 8,000 messages on 09/19/2026.");
    }

    [Fact]
    public void Write_TellsTheChatAndTheNumbersApartFromTheText()
    {
        // Arrange
        var quiet = new QuietSignal(Petro, 0.5, 42, QuietRule.LongTermRhythm, 4.63, 12.4);

        // Act
        var sentence = SignalWriter.Write(quiet, StoredNames);

        // Assert
        sentence.Fragments.Should().ContainSingle(fragment => fragment.Kind == SentenceFragmentKind.Subject)
            .Which.Should().Be(new SentenceFragment(SentenceFragmentKind.Subject, "Петро"));
        sentence.Fragments.Where(fragment => fragment.Kind == SentenceFragmentKind.Emphasis).Select(fragment => fragment.Text)
            .Should().Equal("42 days", "4.6 days");
    }

    [Fact]
    public void Write_ForANamelessChat_NamesItNoNameWithItsId()
    {
        // Arrange
        var milestone = new MilestoneSignal(Nameless, 0.1, 1000, new DateTime(2026, 10, 1));

        // Act
        var sentence = SignalWriter.Write(milestone, StoredNames);

        // Assert
        sentence.Text.Should().Be($"No name · {TestPeople.NamelessMemberId} passed 1,000 messages on 10/01/2026.");
    }

    [Fact]
    public void Group_Quiet_SaysHowOftenTheGroupUsedToWrite()
    {
        // Arrange
        var quiet = new QuietSignal(Developers, 0.5, 30, QuietRule.LongTermRhythm, 3.25, 9);

        // Act
        var sentence = SignalWriter.Write(quiet, StoredNames);

        // Assert
        sentence.Text.Should().Be(
            "Games! Games! Games! has been quiet for 30 days; the group used to write every 3.3 days on average.");
    }

    [Theory]
    [InlineData(true, "September was the busiest month in Games! Games! Games! since Nov 2025: 168 messages.")]
    [InlineData(false, "September was the busiest month ever in Games! Games! Games!: 168 messages.")]
    public void Group_Busier_IsTheGroupsBusiestMonth_NotYours(bool hasEarlierMonth, string expected)
    {
        // Arrange
        DateTime? since = hasEarlierMonth ? new DateTime(2025, 11, 1) : null;
        var busier = new BusierSignal(Developers, 0.4, new DateTime(2026, 9, 1), 168, since);

        // Act
        var sentence = SignalWriter.Write(busier, StoredNames);

        // Assert
        sentence.Text.Should().Be(expected);
    }

    [Theory]
    [InlineData(1, "Games! Games! Games! started in May and is already my busiest group of the last 3 months.")]
    [InlineData(2, "Games! Games! Games! started in May and is already my 2nd busiest group of the last 3 months.")]
    public void Group_Newcomer_RanksAmongGroups(int rank, string expected)
    {
        // Arrange
        var newcomer = new NewcomerSignal(Developers, 0.7, new DateTime(2026, 5, 20), rank);

        // Act
        var sentence = SignalWriter.Write(newcomer, StoredNames);

        // Assert
        sentence.Text.Should().Be(expected);
    }

    [Fact]
    public void Group_Streak_IsInTheGroup()
    {
        // Arrange
        var streak = new StreakSignal(Developers, 0.3, 15, LongestSince: null);

        // Act
        var sentence = SignalWriter.Write(streak, StoredNames);

        // Assert
        sentence.Text.Should().Be("15 days in a row in Games! Games! Games! — the longest ever.");
    }

    [Fact]
    public void ChatListNote_NamesTheListsDay_OrSaysItHasNone()
    {
        // Act
        var dated = SignalWriter.ChatListNote(new DateTime(2026, 7, 18));
        var undated = SignalWriter.ChatListNote(null);

        // Assert
        dated.Should().Be("Quiet and cooling signals are hidden: the chat list dates from 07/18/2026 and may miss new messages.");
        undated.Should().Be("Quiet and cooling signals are hidden: the chat list has no date and may miss new messages.");
    }

    [Fact]
    public void LastActiveDay_NamesTheDayTheSignalsWereJudgedAgainst()
    {
        // Act
        var text = SignalWriter.LastActiveDay(new DateTime(2026, 10, 16));

        // Assert
        text.Should().Be("Last active day: 10/16/2026");
    }

    [Theory]
    [InlineData(false, "No signals as of 10/16/2026 — every chat keeps its usual rhythm.")]
    [InlineData(true, "No other signals as of 10/16/2026.")]
    public void NoSignals_SaysTheDayTheyWereJudgedAgainst_AndNothingOfTheRhythmWhileSilencesAreHidden(bool isChatListBehind, string text) =>
        SignalWriter.NoSignals(new DateTime(2026, 10, 16), isChatListBehind).Should().Be(text);

    [Fact]
    public void RuleDetailsOf_OnlyQuietAndCooling_HoldTheThresholdsTheirRulesLeaveOut()
    {
        // Act
        var details = Enum.GetValues<ChatSignalKind>().ToDictionary(kind => kind, SignalWriter.RuleDetailsOf);

        // Assert
        details[ChatSignalKind.Quiet].Should().Be(
            "Silent for 14 to 120 days: at least 4× the chat's usual gap between active days, or long enough to have " +
            "held 30 messages at the pace of the 3 months before.");
        details[ChatSignalKind.Cooling].Should().Be(
            "The last 3 months hold at most 40% of the chat's usual pace: its median month over the year before, or over a younger chat's " +
            "own history of at least 3 months, which held at least 30 messages.");
        details.Where(rule => rule.Value is not null).Select(rule => rule.Key).Should().Equal(ChatSignalKind.Quiet, ChatSignalKind.Cooling);
    }

    [Fact]
    public void SteadyYear_IsWordedFromTheThresholds() =>
        SignalWriter.SteadyYear.Should().Be(
            "with messages in at least 9 of its 12 months and none holding over a third of it. A younger chat is judged on its own " +
            "months, at least 3 of them, and before half a year one of them may hold up to half.");

    [Fact]
    public void RuleOf_EveryKind_IsWordedFromTheThresholds()
    {
        // Act
        var rules = Enum.GetValues<ChatSignalKind>().ToDictionary(kind => kind, SignalWriter.RuleOf);

        // Assert
        rules[ChatSignalKind.Quiet].Should().Be(
            "Silent far longer than the chat's usual gap, after a steady year, or a younger chat's steady months.");
        rules[ChatSignalKind.Cooling].Should().Be("The last 3 months run well below the chat's usual monthly pace.");
        rules[ChatSignalKind.Busier].Should().Be("The last full month is the busiest in at least 6 months, with at least 50 messages.");
        rules[ChatSignalKind.Returned].Should().Be(
            "At least 3 messages within the last 14 days after a pause of at least 2 months and 4× the chat's median gap before it.");
        rules[ChatSignalKind.Newcomer].Should().Be(
            "The first message came within the last 6 months, and the chat is already among the 10 busiest of the last 3 months.");
        rules[ChatSignalKind.Streak].Should().Be(
            "Messages every day up to the last active day or the day before it, for at least 14 days in a row or a record run of at least 7 days.");
        rules[ChatSignalKind.Milestone].Should().Be("The chat passed a multiple of 1,000 messages in the last 30 days.");
        Enum.GetValues<ChatSignalKind>().Select(SignalWriter.TitleOf).Should().OnlyHaveUniqueItems();
    }
}
