using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Dialog;

public sealed class ComprehensiveDialogStatisticsTests
{
    private const string AliceId = ConversationScript.AliceId;
    private const string BobId = ConversationScript.BobId;

    private const int PlantedAliceMonologueLength = 7;
    private const int ExpectedDaysWithMessages = 3;
    private const int ExpectedAliceInitiatives = 3;
    private const int ExpectedBobInitiatives = 2;
    private const int ExpectedAliceOpenedDays = 2;
    private const int ExpectedBobOpenedDays = 1;

    private static readonly (IReadOnlyList<Message> Messages, List<User> Users) Fixture = BuildFixture();

    private static readonly DialogAnalysisResult Stats =
        Analyses.PrivateChat(
            targetDialogId: "comprehensive-dialog",
            targetDialogName: "Comprehensive fixture",
            messages: Fixture.Messages,
            users: Fixture.Users);

    private static IReadOnlyList<Message> Messages => Fixture.Messages;

    [Fact]
    public void Aggregate_MessagesCount_EqualsFixtureSize()
    {
        // Arrange
        int expected = Messages.Count;

        // Act
        var aggregate = Stats.UsersStatistics[0];

        // Assert
        aggregate.User.Should().BeNull();
        aggregate.CountStatistics.MessagesCount.Should().Be(expected);
    }

    [Fact]
    public void PerUserMessageCounts_SumToFixtureSize()
    {
        // Arrange
        int expected = Messages.Count;

        // Act
        int perUserTotal = Stats.UsersStatistics
            .Skip(1)
            .Sum(s => s.CountStatistics.MessagesCount);

        // Assert
        perUserTotal.Should().Be(expected);
    }

    [Fact]
    public void Aggregate_ForwardedMessagesCount_EqualsFixtureForwarded()
    {
        // Arrange
        int expected = Messages.Count(m => m.IsForwarded);

        // Act
        int actual = Stats.UsersStatistics[0].CountStatistics.ForwardedMessagesCount;

        // Assert
        actual.Should().Be(expected);
    }

    [Fact]
    public void MediaCounts_MatchFixtureByType()
    {
        // Arrange
        long expectedTotalSize = Messages
            .Where(m => m.Media.Type != MediaType.None)
            .Sum(m => m.Media.Size.Bytes);

        // Act
        var media = Stats.UsersStatistics[0].MediaStatistics;

        // Assert
        media.CountOf(MediaType.Photo).Should().Be(CountByMedia(MediaType.Photo));
        media.CountOf(MediaType.Video).Should().Be(CountByMedia(MediaType.Video));
        media.CountOf(MediaType.Audio).Should().Be(CountByMedia(MediaType.Audio));
        media.CountOf(MediaType.File).Should().Be(CountByMedia(MediaType.File));
        media.CountOf(MediaType.VoiceMsg).Should().Be(CountByMedia(MediaType.VoiceMsg));
        media.CountOf(MediaType.VideoMsg).Should().Be(CountByMedia(MediaType.VideoMsg));
        media.CountOf(MediaType.Sticker).Should().Be(CountByMedia(MediaType.Sticker));
        ((long)media.TotalMediaSize).Should().Be(expectedTotalSize);
    }

    [Fact]
    public void CallStatistics_MatchFixture()
    {
        // Arrange
        var allCalls = Messages.Where(m => m.Call.Type != CallType.None).Select(m => m.Call).ToList();

        // Act
        var calls = Stats.UsersStatistics[0].CallStatistics;

        // Assert
        calls.AudioCallsCount.Should().Be(allCalls.Count(c => c.Type == CallType.AudioCall));
        calls.VideoCallsCount.Should().Be(allCalls.Count(c => c.Type == CallType.VideoCall));
        calls.TotalCallsCount.Should().Be(allCalls.Count);
        calls.TotalDurationSeconds.Should().Be(allCalls.Sum(c => (long)c.Duration));
        calls.MissedCallsCount.Should().Be(allCalls.Count(c => c.Duration == 0));
    }

    [Fact]
    public void RepliesAndEdits_MatchFixture()
    {
        // Arrange
        int expectedReplies = Messages.Count(m => !string.IsNullOrEmpty(m.ReplyToMessageId));
        int expectedEdits = Messages.Count(m => m.EditDate.HasValue);

        // Act
        var replies = Stats.UsersStatistics[0].Replies;
        var edits = Stats.UsersStatistics[0].Edits;

        // Assert
        replies.TotalReplies.Should().Be(expectedReplies);
        replies.TotalMessages.Should().Be(Messages.Count);
        edits.EditedMessagesCount.Should().Be(expectedEdits);
        edits.TotalMessages.Should().Be(Messages.Count);
    }

    [Fact]
    public void Reactions_MatchFixture()
    {
        // Arrange
        var withReactions = Messages.Where(m => m.Reactions.Count > 0).ToList();
        var flatReactions = withReactions.SelectMany(m => m.Reactions).ToList();

        // Act
        var reactions = Stats.UsersStatistics[0].Reactions;

        // Assert
        reactions.MessagesWithReactions.Should().Be(withReactions.Count);
        reactions.TotalReactions.Should().Be(flatReactions.Sum(r => r.Count));
        reactions.UniqueReactionTypes.Should().Be(flatReactions.Select(r => r.Emoji).Distinct().Count());
    }

    [Fact]
    public void DateRange_MatchesFixture()
    {
        // Arrange
        var firstExpected = Messages.Min(m => m.Date);
        var lastExpected = Messages.Max(m => m.Date);

        // Act
        var date = Stats.UsersStatistics[0].DateStatistics;

        // Assert
        date.FirstMessageDate.Should().Be(firstExpected);
        date.LastMessageDate.Should().Be(lastExpected);
        date.DaysWithMessages.Should().Be(ExpectedDaysWithMessages);
    }

    [Fact]
    public void DateHistograms_SumToTotalMessages()
    {
        // Arrange
        int expected = Messages.Count;

        // Act
        var date = Stats.UsersStatistics[0].DateStatistics;

        // Assert
        date.GroupedByHours.Sum(h => h.MessagesCount).Should().Be(expected);
        date.GroupedByDays.Sum().Should().Be(expected);
        date.GroupedByDaysAndHours.Sum(d => d.MessagesCount).Should().Be(expected);
    }

    [Fact]
    public void YearOverYear_CoversFixtureYears()
    {
        // Arrange
        var fixtureYears = Messages.Select(m => m.Date.Year).Distinct().OrderBy(y => y).ToList();

        // Act
        var statYears = Stats.YearOverYear.ByYear.Select(y => y.Year).ToList();

        // Assert
        statYears.Should().Equal(fixtureYears);
        Stats.YearOverYear.ByYear.Sum(y => y.TotalForYear).Should().Be(Messages.Count);
    }

    [Fact]
    public void Monologue_LongestForAlice_AtLeastPlantedLength()
    {
        // Arrange

        // Act
        var alice = Stats.MonologueStatistics.UsersResults.Single(r => r.UserId == AliceId);

        // Assert
        alice.LongestMonologueLength.Should().BeGreaterThanOrEqualTo(PlantedAliceMonologueLength);
    }

    [Fact]
    public void Initiative_PerUserCounts_MatchPlantedGaps()
    {
        // Arrange

        // Act
        int total = Stats.InitiativeStatistics.TotalInitiatives;
        var alice = Stats.InitiativeStatistics.UsersResults.Single(r => r.UserId == AliceId);
        var bob = Stats.InitiativeStatistics.UsersResults.Single(r => r.UserId == BobId);

        // Assert
        total.Should().Be(ExpectedAliceInitiatives + ExpectedBobInitiatives);
        alice.InitiativesCount.Should().Be(ExpectedAliceInitiatives);
        bob.InitiativesCount.Should().Be(ExpectedBobInitiatives);
    }

    [Fact]
    public void DailyOpener_PerUserDays_MatchPlanted()
    {
        // Arrange

        // Act
        int totalDays = Stats.DailyOpenerStatistics.TotalDays;
        var alice = Stats.DailyOpenerStatistics.UsersResults.Single(r => r.UserId == AliceId);
        var bob = Stats.DailyOpenerStatistics.UsersResults.Single(r => r.UserId == BobId);

        // Assert
        totalDays.Should().Be(ExpectedDaysWithMessages);
        alice.DaysOpened.Should().Be(ExpectedAliceOpenedDays);
        bob.DaysOpened.Should().Be(ExpectedBobOpenedDays);
    }

    [Fact]
    public void ConversationFlow_FirstStarter_IsAlice_LastCloser_IsBob()
    {
        // Arrange

        // Act
        var flow = Stats.ConversationFlow;

        // Assert
        flow.FirstStarterUserId.Should().Be(AliceId);
        flow.LastCloserUserId.Should().Be(BobId);
    }

    [Fact]
    public void Sessions_CoverAllMessagesAndExceedOne()
    {
        // Arrange
        int expected = Messages.Count;

        // Act
        var sessions = Stats.SessionStatistics;
        int totalInSessions = sessions.Sessions.Sum(s => s.Messages.Count);

        // Assert
        totalInSessions.Should().Be(expected);
        sessions.SessionsCount.Should().BeGreaterThan(1);
    }

    [Fact]
    public void RapidFireMessaging_PercentageInValidRange()
    {
        // Arrange

        // Act
        var results = Stats.RapidFireMessaging.UsersResults;

        // Assert
        results.Should().AllSatisfy(r =>
        {
            r.RapidFireMessagesPercentage.Should().BeInRange(0, 100);
            (r.AverageBurstSize is null).Should().Be(r.RapidFireBurstsCount == 0);
            (r.LongestBurstSize is null).Should().Be(r.RapidFireBurstsCount == 0);
            r.Username.Should().NotBeNullOrWhiteSpace();
        });
    }

    [Fact]
    public void StylometricFingerprint_HasEightFiniteNonNegativeDimensions()
    {
        // Arrange

        // Act
        var allUserStats = Stats.UsersStatistics;

        // Assert
        foreach (var per in allUserStats)
        {
            per.StylometricFingerprint.Dimensions.Should().HaveCount(8);
            per.StylometricFingerprint.Dimensions.Should().AllSatisfy(d =>
            {
                if (d.RawValue is not { } raw)
                    return;

                raw.Should().BeGreaterThanOrEqualTo(0);
                double.IsFinite(raw).Should().BeTrue();
            });
        }
    }

    [Fact]
    public void ActivitySynchrony_ScoresWithinUnitInterval()
    {
        // Arrange

        // Act
        var sync = Stats.ActivitySynchrony;

        // Assert
        sync.ByHour.Should().HaveCount(24);
        sync.OverallSyncScore.Should().BeInRange(0, 1);
        sync.ByHour.Should().AllSatisfy(h => h.OverlapScore.Should().BeInRange(0, 1));
    }

    private static int CountByMedia(MediaType type) => Messages.Count(m => m.Media.Type == type);

    private static (IReadOnlyList<Message> Messages, List<User> Users) BuildFixture()
    {
        var users = new List<User>
        {
            new() { Id = AliceId, FirstName = "Alice", LastName = "Anders" },
            new() { Id = BobId,   FirstName = "Bob",   LastName = "Brown"  },
        };

        var monday = new DateTime(2025, 1, 6, 0, 0, 0, DateTimeKind.Utc);
        var script = new ConversationScript(monday.AddHours(9));

        script.A("Good morning!", gapSec: 0);
        script.B("Hi! How are you?");
        script.A("Doing well, thanks :)");
        script.B("What are you up to today?");
        script.A("Tons of meetings, as usual", forwarded: true);
        script.B("Sounds exhausting");
        script.A("It is", reactions: [new Reaction { Emoji = "👍", Count = 1 }]);
        script.B("Hang in there!");
        string greetingId = script.A("Thanks 🙂");
        script.B("See you tonight", replyTo: greetingId);
        script.Alternate(BobId, count: 30);

        // 17:00 Mon — 7h40m gap → new session and Alice initiative #2.
        script.SetTime(monday.AddHours(17));
        script.A("Done with work!", gapSec: 0);
        script.B("Same, just finished", media: MediaType.Photo, mediaSize: 250_000);
        script.A("What are you watching?");
        script.B("Nothing yet");
        string planId = script.A("Movie?");
        script.B("Suggest one", replyTo: planId);
        script.A("Inception, as always 😆");
        script.B("I'm in");
        script.Alternate(AliceId, count: 12);

        script.SetTime(monday.AddDays(1).AddHours(9));
        script.B("Good morning!", gapSec: 0);
        script.A("Hi!");
        script.B("Sleep well?");
        script.A("Great, thanks");
        script.B("Not really for me", media: MediaType.VoiceMsg, mediaSize: 80_000);
        script.A("Why?", editAfterMinutes: 0.5);
        script.B("Cat was jumping around all night");

        script.AliceMonologue(count: PlantedAliceMonologueLength);
        script.AudioCall(AliceId, durationSeconds: 60);

        script.B("Oh wow", media: MediaType.Sticker, mediaSize: 0);
        script.A("Whole stream of thoughts, sorry 😅", forwarded: true);
        script.B("It's fine, nice to read");
        script.A("By the way — the report", media: MediaType.File, mediaSize: 1_200_000);
        script.B("Thanks, will check");
        script.A("Okay", reactions: [new Reaction { Emoji = "❤️", Count = 1 }]);
        script.B("Hey, let's say 18:00");
        script.A("Agreed");
        script.B("Talk soon then");
        script.A("Talk soon!");

        script.SetTime(monday.AddDays(2).AddHours(9));
        script.A("Hey again 👋", gapSec: 0);
        script.B("Good morning");
        script.A("What are you up to today?", editAfterMinutes: 90);
        script.B("Got a call with the team", media: MediaType.Audio, mediaSize: 200_000);
        script.A("Off-grid for now?");
        script.B("Yep");
        script.A("Got it", media: MediaType.VoiceMsg, mediaSize: 70_000);
        script.AudioCall(BobId, durationSeconds: 0);
        script.B("Missed it :(");
        script.A("Will call back later");
        script.B("Alright");
        script.A("Talk soon then");
        script.B("Talk soon");

        // 18:00 Wed — ~9h gap → Bob initiative #2.
        script.SetTime(monday.AddDays(2).AddHours(18));
        script.B("Around?", gapSec: 0);
        script.A("Yes, call me");
        script.VideoCall(AliceId, durationSeconds: 600);
        script.B("That was great", media: MediaType.VideoMsg, mediaSize: 600_000);
        script.A("Agreed!", reactions: [new Reaction { Emoji = "🎉", Count = 2 }]);
        script.B("Catch up tomorrow?");
        script.A("Yes, let's");
        script.B("Same time?");
        script.A("At 18:00", forwarded: true);
        script.B("Noted");
        script.A("Cool, till tomorrow");
        script.B("Till tomorrow!");
        script.A("Good night 🌙");
        script.B("Good night");

        return (script.Messages, users);
    }
}
