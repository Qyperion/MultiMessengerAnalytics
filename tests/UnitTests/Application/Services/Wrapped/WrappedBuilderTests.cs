using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped.WrappedBuilderFixtures;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped;

public class WrappedBuilderTests
{
    private static readonly string[] Phrases = ["alpha beta gamma", "delta epsilon", "alpha zeta", "gamma gamma theta", "hello"];

    [Fact]
    public void Build_NoMessagesInYear_ReturnsEmpty_WithTheOwnerAndTheYears()
    {
        // Arrange
        var history = Private(
            TestMessages.Text("1", UserA.Id, new DateTime(2024, 6, 1, 12, 0, 0), "hello"),
            TestMessages.Text("2", UserB.Id, new DateTime(2023, 6, 2, 12, 0, 0), "hi"));

        // Act
        var result = Build(history, 2025);

        // Assert
        result.HasData.Should().BeFalse();
        result.Year.Should().Be(2025);
        result.RecipientName.Should().Be("Bob");
        result.AvailableYears.Should().Equal(2024, 2023);
        result.Owner.Name.Should().Be("Alice");
        result.Owner.Messages.Should().Be(0);
    }

    [Fact]
    public void Build_ReadsEveryCountOffTheYearSlice()
    {
        // Arrange
        var history = Private([.. SeveralYears()]);
        var slice = Slice(history, 2024);
        var everyone = slice.UsersStatistics.Single(statistics => statistics.User is null);
        var owner = slice.UsersStatistics.Single(statistics => statistics.User?.Id == OwnerId);

        // Act
        var result = Build(history, 2024);

        // Assert
        result.TotalMessages.Should().Be(everyone.CountStatistics.MessagesCount);
        result.Owner.Messages.Should().Be(owner.CountStatistics.MessagesCount);
        result.Owner.Words.Should().Be(owner.CountStatistics.WordsCount);
        result.Calendar.DaysWithMessages.Should().Be(everyone.DateStatistics.DaysWithMessages);
        result.Calendar.Days.Sum(day => day.Messages).Should().Be(result.TotalMessages);
        result.Calendar.LongestStreak.Should().Be(slice.Highlights.LongestStreak);
        result.Calendar.LongestSilence.Should().Be(slice.Highlights.LongestSilence);
        result.Calendar.BiggestDay!.Day.Should().Be(slice.Highlights.BiggestDay!.Date);
        result.Calendar.BiggestDay.Messages.Should().Be(slice.Highlights.BiggestDay.MessagesCount);
        result.SessionsCount.Should().Be(slice.SessionStatistics.SessionsCount);
        result.ConversationTransitionsCount.Should().Be(slice.ConversationFlow.AnalyzedTransitionsCount);
        result.Owner.ConversationsStarted.Should().Be(slice.ConversationFlow.ResultByUserId[OwnerId].ReviverCount);
        result.Owner.ConversationsEnded.Should().Be(slice.ConversationFlow.ResultByUserId[OwnerId].KillerCount);
        result.Owner.DaysOpened.Should().Be(
            slice.DailyOpenerStatistics.UsersResults.Single(user => user.UserId == OwnerId).DaysOpened);
        result.Owner.ConversationalReplies.Should().Be(slice.ResponseLatency.ResultByUserId[OwnerId].TurnsCount);
        result.Owner.TopWords.Select(word => word.Word).Should().Equal(
            owner.WordsStatistics.WordsCounts.WhereShown(false, slice.CommonWords).Where(word => word.Word.Length >= 3).Take(5).Select(word => word.Word));
        result.WordOfTheYear.Should().BeEquivalentTo(slice.Highlights.TopWords.WhereShown(false, slice.CommonWords).First());
        result.MonthlyMessages.Sum().Should().Be(result.TotalMessages);
        result.Owner.MonthlyMessages.Sum().Should().Be(result.Owner.Messages);
    }

    [Fact]
    public void Build_TopWords_LeaveCommonWordsOut_UnlessTheUserShowsThem()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var history = Private([.. Enumerable.Range(0, 3)
            .Select(i => TestMessages.Text($"a{i}", UserA.Id, when.AddMinutes(i),
                i == 0 ? "так але для завтра" : "так але для"))]);

        // Act
        var hidden = Build(history, 2024);
        var shown = Build(history, 2024, showCommonWords: true);

        // Assert
        hidden.Owner.TopWords.Select(word => word.Word).Should().Equal("завтра");
        shown.Owner.TopWords.Select(word => word.Word).Should().BeEquivalentTo("так", "але", "для", "завтра");
    }

    [Fact]
    public void Build_TheOwnersPart_CountsOnlyTheOwnersMessages_WhileTheTotalCountsEveryone()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var messages = new List<Message>();
        for (int i = 0; i < 3; i++)
            messages.Add(TestMessages.Text($"a{i}", UserA.Id, when.AddMinutes(i), "alpha beta 😀"));
        for (int i = 0; i < 5; i++)
            messages.Add(TestMessages.Text($"b{i}", UserB.Id, when.AddHours(1).AddMinutes(i), "delta epsilon zeta 🔥"));

        // Act
        var result = Build(Private([.. messages]), 2024);

        // Assert
        result.TotalMessages.Should().Be(8);
        result.Owner.Messages.Should().Be(3);
        result.Owner.Share.Should().BeApproximately(3.0 / 8, 1e-9);
        result.Owner.TopWords.Select(word => word.Word).Should().BeEquivalentTo("alpha", "beta");
        result.People.Select(person => person.UserId).Should().Equal(UserB.Id, UserA.Id);
    }

    [Fact]
    public void Build_Hours_AreEachParticipantsOwn()
    {
        // Arrange
        var messages = new List<Message>();
        for (int i = 0; i < 2; i++)
            messages.Add(TestMessages.Text($"a{i}", UserA.Id, new DateTime(2024, 6, 1, 9, 10 * i, 0), "morning"));
        for (int i = 0; i < 5; i++)
            messages.Add(TestMessages.Text($"b{i}", UserB.Id, new DateTime(2024, 6, 1, 21, 10 * i, 0), "evening"));

        // Act
        var result = Build(Private([.. messages]), 2024);

        // Assert
        result.Owner.HourlyMessages[9].Should().Be(2);
        result.Owner.HourlyMessages.Sum().Should().Be(2);
        result.Partner!.HourlyMessages[21].Should().Be(5);
        result.HourlyMessages.Sum().Should().Be(7);
    }

    [Fact]
    public void Build_InAPrivateChat_NamesThePartner_EvenInAYearTheyWroteNothing()
    {
        // Arrange
        var history = Private(
            TestMessages.Text("a1", UserA.Id, new DateTime(2024, 6, 1, 10, 0, 0), "hi"),
            TestMessages.Text("b1", UserB.Id, new DateTime(2023, 6, 1, 10, 0, 0), "hi"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.Partner.Should().NotBeNull();
        result.Partner!.Name.Should().Be("Bob");
        result.Partner.Messages.Should().Be(0);
        result.InGroup.Should().BeNull();
        result.OwnerCalendar.Should().BeNull();
    }

    [Fact]
    public void Build_TellsABotChat_ByTheWholeHistory_EvenInAYearTheBotWroteNothing()
    {
        // Arrange
        Message[] messages =
        [
            TestMessages.Text("a1", UserA.Id, new DateTime(2024, 6, 1, 10, 0, 0), "/start"),
            TestMessages.Text("b1", UserB.Id, new DateTime(2023, 6, 1, 10, 0, 0), "hi"),
        ];
        var withBot = Analyses.PrivateChat("bot", "Bot", messages, [UserA, UserB with { IsBot = true }]);

        // Act
        var botYear = Build(withBot, 2024);
        var personYear = Build(Private(messages), 2024);

        // Assert
        botYear.IsBotDialog.Should().BeTrue();
        personYear.IsBotDialog.Should().BeFalse();
    }

    [Fact]
    public void Build_ExclusiveWords_AreWordsUsedFiveTimesThatTheOtherSideNeverUsed()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var messages = new List<Message>();
        for (int i = 0; i < 5; i++)
            messages.Add(TestMessages.Text($"a{i}", UserA.Id, when.AddMinutes(i), "alpha shared"));
        for (int i = 0; i < 6; i++)
            messages.Add(TestMessages.Text($"b{i}", UserB.Id, when.AddHours(1).AddMinutes(i), i < 4 ? "shared beta gamma" : "shared beta"));
        messages.Add(TestMessages.Text("b-last", UserB.Id, when.AddHours(2), "beta"));

        // Act
        var result = Build(Private([.. messages]), 2024);

        // Assert
        result.Owner.ExclusiveWords.Select(word => word.Word).Should().Equal("alpha");
        result.Partner!.ExclusiveWords.Select(word => word.Word).Should().Equal("beta");
    }

    [Fact]
    public void Build_Reactions_InAPrivateChat_LeaveOutTheAuthorsOwnTaps()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var mine = TestMessages.Text("a1", UserA.Id, when, "mine");
        mine.Reactions =
        [
            new Reaction { Emoji = "👍", Count = 2, ReactorUserIds = [UserA.Id, UserB.Id] },
            new Reaction { Emoji = "🔥", Count = 1, ReactorUserIds = [UserA.Id] },
        ];
        var theirs = TestMessages.Text("b1", UserB.Id, when.AddMinutes(1), "theirs");
        theirs.Reactions =
        [
            new Reaction { Emoji = "😂", Count = 1, ReactorUserIds = [UserA.Id] },
            new Reaction { Emoji = "❤", Count = 1, ReactorUserIds = [UserB.Id] },
        ];

        // Act
        var result = Build(Private(mine, theirs), 2024);

        // Assert
        result.Owner.ReactionsGiven.Should().Be(1);
        result.Owner.FavoriteReaction.Should().Be(new ReactionSummary("😂", 1));
        result.Partner!.ReactionsGiven.Should().Be(1);
        result.Partner.FavoriteReaction.Should().Be(new ReactionSummary("👍", 1));
        result.TopReactions.Sum(reaction => reaction.Count).Should().Be(5);
    }

    [Fact]
    public void Build_Reactions_InAPrivateChat_AreTheOnesOnTheOtherSidesMessages()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var mine = TestMessages.Text("a1", UserA.Id, when, "mine");
        mine.Reactions = [new Reaction { Emoji = "👍", Count = 2 }, new Reaction { Emoji = "❤", Count = 1 }];
        var theirs = TestMessages.Text("b1", UserB.Id, when.AddMinutes(1), "theirs");
        theirs.Reactions = [new Reaction { Emoji = "😂", Count = 3 }, new Reaction { Emoji = "5386684580335983913", Count = 1, IsCustomEmoji = true }];

        // Act
        var result = Build(Private(mine, theirs), 2024);

        // Assert
        result.Owner.ReactionsGiven.Should().Be(4);
        result.Owner.FavoriteReaction.Should().Be(new ReactionSummary("😂", 3));
        result.Partner!.ReactionsGiven.Should().Be(3);
        result.Partner.FavoriteReaction.Should().Be(new ReactionSummary("👍", 2));
        result.TopReactions.Select(reaction => reaction.Emoji).Should().Equal(
            "😂", "👍", ReactionLabel.CustomEmojiGlyph, "❤");
    }

    [Fact]
    public void Build_TopReaction_ShowsACustomEmojiThroughThePlaceholder()
    {
        // Arrange
        var message = TestMessages.Text("1", UserA.Id, new DateTime(2024, 6, 1, 12, 0, 0), "hello");
        message.Reactions =
        [
            new Reaction { Emoji = "5386684580335983913", Count = 2, IsCustomEmoji = true },
            new Reaction { Emoji = "5370824412868122831", Count = 2, IsCustomEmoji = true },
            new Reaction { Emoji = "👍", Count = 3 },
        ];

        // Act
        var result = Build(Private(message), 2024);

        // Assert
        result.TopReaction.Should().Be(new ReactionSummary(ReactionLabel.CustomEmojiGlyph, 4));
    }

    [Theory]
    [InlineData(9, null)]
    [InlineData(10, 20.0)]
    public void Build_MeanMessageLength_NeedsTenTextMessages(int texts, double? length)
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var history = Private([.. Enumerable.Range(0, texts).Select(i => TestMessages.Text($"a{i}", UserA.Id, when.AddMinutes(i), new string('a', 20)))]);

        // Act
        var result = Build(history, 2024);

        // Assert
        result.Owner.MeanMessageLength.Should().Be(length);
    }

    [Fact]
    public void Build_StyleInAPrivateChat_IsLeftOut()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var history = Private(
            TestMessages.Text("a1", UserA.Id, when, new string('a', 20)),
            TestMessages.Text("b1", UserB.Id, when.AddMinutes(1), new string('b', 10)),
            TestMessages.Text("b2", UserB.Id, when.AddMinutes(2), new string('b', 10)));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.StyleComparison.Should().BeNull();
    }

    [Fact]
    public void Build_TotalCallTime_SumsOnlyTheYearsCalls()
    {
        // Arrange
        var history = Private(
            CreateCall("c1", UserA.Id, new DateTime(2024, 1, 1, 12, 0, 0), durationSec: 120),
            CreateCall("c2", UserA.Id, new DateTime(2024, 7, 1, 12, 0, 0), durationSec: 300),
            CreateCall("c3", UserA.Id, new DateTime(2023, 12, 31, 12, 0, 0), durationSec: 9000),
            TestMessages.Text("m1", UserA.Id, new DateTime(2024, 5, 1, 12, 0, 0), "hi"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.TotalCallTime.Should().Be(TimeSpan.FromSeconds(420));
        result.TotalCallsCount.Should().Be(2);
        result.LongestCallSeconds.Should().Be(300);
    }

    [Fact]
    public void Build_AverageCall_StandsOnTheYearsCallsWithAKnownLength()
    {
        // Arrange
        var history = Private(
            CreateCall("c1", UserA.Id, new DateTime(2024, 1, 1, 12, 0, 0), durationSec: 120),
            CreateCall("c2", UserA.Id, new DateTime(2024, 7, 1, 12, 0, 0), durationSec: 300),
            CreateCall("missed", UserB.Id, new DateTime(2024, 7, 2, 12, 0, 0), durationSec: 0),
            CreateCall("elsewhere", UserB.Id, new DateTime(2024, 7, 3, 12, 0, 0), durationSec: 0, CallDiscardReason.Answered),
            TestMessages.Text("m1", UserA.Id, new DateTime(2024, 5, 1, 12, 0, 0), "hi"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.TotalCallsCount.Should().Be(4);
        result.TimedCallsCount.Should().Be(2);
        result.AverageCallTime.Should().Be(TimeSpan.FromSeconds(210));
    }

    [Fact]
    public void Build_PreviousYear_FirstYearOfData_IsAbsent()
    {
        // Arrange
        var history = Private(
            TestMessages.Text("1", UserA.Id, new DateTime(2024, 6, 1, 12, 0, 0), "hello"),
            TestMessages.Text("2", UserB.Id, new DateTime(2024, 6, 2, 12, 0, 0), "hi"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.PreviousYear.Should().BeNull();
    }

    [Fact]
    public void Build_PreviousYear_GivesTheChangeAndItsMonths()
    {
        // Arrange
        var messages = new List<Message>();
        for (int i = 0; i < 100; i++)
            messages.Add(TestMessages.Text($"a{i}", UserA.Id, new DateTime(2023, 1, 1, 12, 0, 0).AddHours(i), "x"));
        for (int i = 0; i < 150; i++)
            messages.Add(TestMessages.Text($"b{i}", UserA.Id, new DateTime(2024, 1, 1, 12, 0, 0).AddHours(i), "y"));

        // Act
        var result = Build(Private([.. messages]), 2024);

        // Assert
        var previous = result.PreviousYear!;
        previous.Year.Should().Be(2023);
        previous.Messages.Should().Be(100);
        previous.ChangePercentage.Should().BeApproximately(50.0, 0.001);
        previous.CoveredFrom.Should().BeNull();
        previous.MonthlyMessages.Should().HaveCount(12);
        previous.MonthlyMessages.Sum().Should().Be(100);
        result.MonthlyMessages[0].Should().Be(150);
    }

    [Fact]
    public void Build_PreviousYear_TheChatBeganIn_SaysFromWhichDay()
    {
        // Arrange: the chat began on 25 May 2023, an hour past midnight, which is still 24 May's statistics day.
        var messages = new List<Message> { TestMessages.Text("first", UserA.Id, new DateTime(2023, 5, 25, 1, 0, 0), "hello") };
        for (int i = 0; i < 100; i++)
        {
            messages.Add(TestMessages.Text($"a{i}", UserB.Id, new DateTime(2024, 3, 1, 12, 0, 0).AddHours(i), "hi"));
            messages.Add(TestMessages.Text($"b{i}", UserA.Id, new DateTime(2025, 3, 1, 12, 0, 0).AddHours(i), "hey"));
        }
        var history = Private([.. messages]);

        // Act
        var afterFirstYear = Build(history, 2024);
        var afterWholeYear = Build(history, 2025);

        // Assert
        afterFirstYear.PreviousYear!.CoveredFrom.Should().Be(new DateTime(2023, 5, 24));
        afterWholeYear.PreviousYear!.CoveredFrom.Should().BeNull();
    }

    [Fact]
    public void Build_LongestStreak_FollowsTheYearsDays()
    {
        // Arrange
        var history = Private(
            TestMessages.Text("1", UserA.Id, new DateTime(2024, 3, 1, 12, 0, 0), "a"),
            TestMessages.Text("2", UserA.Id, new DateTime(2024, 3, 2, 12, 0, 0), "a"),
            TestMessages.Text("3", UserA.Id, new DateTime(2024, 3, 3, 12, 0, 0), "a"),
            TestMessages.Text("4", UserA.Id, new DateTime(2024, 3, 4, 12, 0, 0), "a"),
            TestMessages.Text("5", UserA.Id, new DateTime(2024, 4, 10, 12, 0, 0), "a"),
            TestMessages.Text("6", UserA.Id, new DateTime(2024, 4, 11, 12, 0, 0), "a"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.Calendar.LongestStreak!.PeriodDuration.Should().Be(4);
        result.Calendar.DaysWithMessages.Should().Be(6);
    }

    [Fact]
    public void Build_LongestSilence_IsCutAtTheYearsEdges()
    {
        // Arrange
        var history = Private(
            TestMessages.Text("1", UserA.Id, new DateTime(2024, 3, 1, 12, 0, 0), "a"),
            TestMessages.Text("2", UserB.Id, new DateTime(2024, 3, 2, 12, 0, 0), "b"),
            TestMessages.Text("3", UserA.Id, new DateTime(2024, 6, 10, 12, 0, 0), "a"),
            TestMessages.Text("4", UserB.Id, new DateTime(2024, 6, 11, 12, 0, 0), "b"),
            TestMessages.Text("5", UserA.Id, new DateTime(2025, 1, 20, 12, 0, 0), "next year"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.Calendar.LongestSilence.Should().Be(new TimePeriod(new DateTime(2024, 6, 12), new DateTime(2024, 12, 31)));
        Build(history, 2025).Calendar.LongestSilence.Should().Be(new TimePeriod(new DateTime(2025, 1, 1), new DateTime(2025, 1, 19)));
    }

    [Fact]
    public void Build_ForTheYearTheHistoryEndsIn_CountsNoSilenceAfterTheLastMessage()
    {
        // Arrange
        var history = Private(
            TestMessages.Text("1", UserA.Id, new DateTime(2025, 1, 10, 12, 0, 0), "a"),
            TestMessages.Text("2", UserB.Id, new DateTime(2025, 1, 11, 12, 0, 0), "b"),
            TestMessages.Text("3", UserA.Id, new DateTime(2025, 2, 20, 12, 0, 0), "a"),
            TestMessages.Text("4", UserB.Id, new DateTime(2025, 2, 21, 12, 0, 0), "b"));

        // Act
        var result = Build(history, 2025);

        // Assert
        result.Calendar.LongestSilence.Should().Be(new TimePeriod(new DateTime(2025, 1, 12), new DateTime(2025, 2, 19)));
    }

    [Fact]
    public void Build_SyncScore_MeasuresOnlyTheYearsMessages()
    {
        // Arrange — in 2023 both write at 10:00; in 2024 one writes mornings and the other evenings.
        var messages = new List<Message>();
        for (int day = 0; day < 10; day++)
        {
            messages.Add(TestMessages.Text($"a{day}", UserA.Id, new DateTime(2023, 3, 1 + day, 10, 0, 0), "a"));
            messages.Add(TestMessages.Text($"b{day}", UserB.Id, new DateTime(2023, 3, 1 + day, 10, 30, 0), "b"));
            messages.Add(TestMessages.Text($"c{day}", UserA.Id, new DateTime(2024, 3, 1 + day, 9, 0, 0), "c"));
            messages.Add(TestMessages.Text($"d{day}", UserB.Id, new DateTime(2024, 3, 1 + day, 21, 0, 0), "d"));
        }
        var history = Private([.. messages]);

        // Act
        var result = Build(history, 2023);

        // Assert
        result.SyncScorePercentage.Should().BeApproximately(100, 1e-9);
        history.ActivitySynchrony.OverallSyncScore.Should().BeApproximately(0.5, 1e-9,
            "the whole history mixes the in-sync year with the out-of-sync one");
    }

    [Fact]
    public void Build_ServiceMessages_GiveNoYear_NoFirstDay_AndNoMessageToAnyCount()
    {
        // Arrange — the contact joined in 2021, the talk began in June 2023.
        var history = Private(
            TestMessages.Service("joined", new DateTime(2021, 3, 1, 12, 0, 0)),
            TestMessages.Text("1", UserB.Id, new DateTime(2023, 6, 10, 12, 0, 0)),
            TestMessages.Service("pinned", new DateTime(2023, 7, 1, 12, 0, 0)),
            TestMessages.Text("2", UserA.Id, new DateTime(2024, 2, 1, 12, 0, 0)),
            TestMessages.Text("3", UserB.Id, new DateTime(2024, 2, 2, 12, 0, 0)),
            TestMessages.Service("theme", new DateTime(2024, 5, 1, 12, 0, 0)),
            TestMessages.Service("photo", new DateTime(2025, 1, 10, 12, 0, 0)));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.AvailableYears.Should().Equal(2024, 2023);
        result.TotalMessages.Should().Be(2);
        result.MonthlyMessages.Sum().Should().Be(2);
        result.Calendar.DaysWithMessages.Should().Be(2);
        result.PreviousYear.Should().BeEquivalentTo(new
        {
            Messages = 1,
            ChangePercentage = 100.0,
            CoveredFrom = new DateTime(2023, 6, 10),
        });
        result.PreviousYear!.MonthlyMessages.Sum().Should().Be(1);
        result.Milestones!.FirstDay.Should().Be(new DateTime(2023, 6, 10));
        result.Milestones.YearNumber.Should().Be(2);
        result.Milestones.Years.Should().Equal(new WrappedYearTotal(2023, 1), new WrappedYearTotal(2024, 2));
    }

    [Fact]
    public void Build_Milestone_IsReachedByTheThousandthWrittenMessage_NotByAServiceOne()
    {
        // Arrange
        var start = new DateTime(2024, 1, 1, 12, 0, 0);
        List<Message> messages = [.. Enumerable.Range(0, 1_000).Select(i => TestMessages.Text($"m{i}", UserA.Id, start.AddMinutes(30 * i)))];
        var shortOfAThousand = Private([.. messages.Take(999), .. ServiceLines(5)]);
        var aThousand = Private([.. messages, .. ServiceLines(5)]);

        // Act & Assert
        Build(shortOfAThousand, 2024).Milestones!.Milestone.Should().BeNull();
        var milestones = Build(aThousand, 2024).Milestones!;
        milestones.Milestone.Should().Be(1_000);
        milestones.MilestoneDay.Should().Be(new DateTime(2024, 1, 22));

        IEnumerable<Message> ServiceLines(int count) =>
            Enumerable.Range(0, count).Select(i => TestMessages.Service($"s{i}", start.AddMinutes(i + 1)));
    }

    [Fact]
    public void Build_Milestone_IsTheThousandCrossedInTheYear_AndTheDayItWasReached()
    {
        // Arrange
        var messages = Burst("old", new DateTime(2023, 1, 1, 12, 0, 0), 990, TimeSpan.FromMinutes(10));
        messages.AddRange(Burst("new", new DateTime(2024, 2, 1, 12, 0, 0), 30, TimeSpan.FromHours(6)));
        var history = Private([.. messages]);

        // Act
        var result = Build(history, 2024);

        // Assert
        var milestones = result.Milestones!;
        milestones.FirstDay.Should().Be(new DateTime(2023, 1, 1));
        milestones.YearNumber.Should().Be(2);
        milestones.Milestone.Should().Be(1_000);
        milestones.MilestoneDay.Should().Be(new DateTime(2024, 2, 3));
        milestones.Years.Should().Equal(new WrappedYearTotal(2023, 990), new WrappedYearTotal(2024, 30));
        Build(history, 2023).Milestones!.Milestone.Should().BeNull("the first year ended short of a thousand");
    }

    [Fact]
    public void Build_Milestone_PrefersTenThousandOverALargerThousand()
    {
        // Arrange
        var messages = Burst("old", new DateTime(2022, 1, 1, 12, 0, 0), 9_990, TimeSpan.FromMinutes(30));
        messages.AddRange(Burst("new", new DateTime(2024, 3, 1, 12, 0, 0), 1_020, TimeSpan.FromMinutes(30)));
        var history = Private([.. messages]);

        // Act
        var result = Build(history, 2024);

        // Assert
        result.Milestones!.Milestone.Should().Be(10_000);
        result.Milestones.Years.Select(year => year.Year).Should().Equal(2022, 2023, 2024);
    }

    [Fact]
    public void Build_FirstAndLongestMessages_NameTheirAuthors()
    {
        // Arrange
        var history = Private(
            TestMessages.Text("old", UserA.Id, new DateTime(2023, 12, 30, 12, 0, 0), "last year"),
            TestMessages.Text("first", UserB.Id, new DateTime(2024, 1, 5, 12, 0, 0), "hello there"),
            TestMessages.Text("long", UserA.Id, new DateTime(2024, 2, 5, 12, 0, 0), new string('x', 320)));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.FirstMessage!.MessageId.Should().Be("first");
        result.FirstMessage.Name.Should().Be("Bob");
        result.FirstMessage.Preview.Should().Be("hello there");
        result.LongestMessage!.MessageId.Should().Be("long");
        result.LongestMessage.Count.Should().Be(320);
        result.LongestMessage.Name.Should().Be("Alice");
    }

    [Fact]
    public void Build_WordsOfTheYears_RunUpToTheWrappedYear_ThroughTheYearsWithAWordUsedThreeTimes()
    {
        // Arrange — the top word of 2022 is used twice.
        var history = Private(
            TestMessages.Text("0", UserB.Id, new DateTime(2022, 5, 1, 12, 0, 0), "kiwi kiwi pear"),
            TestMessages.Text("1", UserA.Id, new DateTime(2023, 5, 1, 12, 0, 0), "apple apple apple pear"),
            TestMessages.Text("2", UserB.Id, new DateTime(2024, 5, 1, 12, 0, 0), "banana banana banana pear"),
            TestMessages.Text("3", UserA.Id, new DateTime(2025, 5, 1, 12, 0, 0), "cherry"));

        // Act
        var result = Build(history, 2024);

        // Assert
        result.WordsOfTheYears.Should().Equal(new WrappedYearWord(2023, "apple"), new WrappedYearWord(2024, "banana"));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Build_TheYearsWordAndEmoji_AreNamedFromThreeUses(int uses, bool named)
    {
        // Arrange
        var history = Private([.. Enumerable.Range(0, uses).Select(i => TestMessages.Text($"{i}", UserA.Id, new DateTime(2024, 5, 1 + i, 12, 0, 0), "apple 😀"))]);

        // Act
        var result = Build(history, 2024);

        // Assert
        (result.WordOfTheYear is not null).Should().Be(named);
        (result.TopEmoji is not null).Should().Be(named);
    }

    [Fact]
    public void Build_LongestSession_NamesWhoStartedAndWhoClosedIt()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var history = Private(
            TestMessages.Text("s1", UserB.Id, when, "hi"),
            TestMessages.Text("s2", UserA.Id, when.AddMinutes(5), "hey"),
            TestMessages.Text("s3", UserA.Id, when.AddMinutes(9), "bye"),
            TestMessages.Text("t1", UserB.Id, when.AddDays(3), "later"));

        // Act
        var result = Build(history, 2024);

        // Assert
        var session = result.LongestSession!;
        session.Messages.Should().Be(3);
        session.AuthorsCount.Should().Be(2);
        session.Duration.Should().Be(TimeSpan.FromMinutes(9));
        session.StarterName.Should().Be("Bob");
        session.CloserName.Should().Be("Alice");
    }

    // Days with one to five messages from 09:00, in runs broken by two-day gaps, from November 2023 into 2025.
    private static IEnumerable<Message> SeveralYears()
    {
        var start = new DateTime(2023, 11, 1, 9, 0, 0);
        int id = 0;
        for (int day = 0; day < 500; day += day % 7 == 3 ? 3 : 1)
        {
            for (int i = 0; i <= day % 5; i++)
            {
                var author = (day + i) % 3 == 0 ? UserB : UserA;
                var date = start.AddDays(day).AddHours(day % 13).AddMinutes(37 * i);
                yield return TestMessages.Text($"m{id++}", author.Id, date, Phrases[(day + i) % Phrases.Length]);
            }
        }
    }

    private static List<Message> Burst(string prefix, DateTime start, int count, TimeSpan step) =>
        Enumerable.Range(0, count)
            .Select(i => TestMessages.Text($"{prefix}{i}", i % 2 == 0 ? UserA.Id : UserB.Id, start + step * i, "x"))
            .ToList();

    private static Message CreateCall(
        string id, string fromId, DateTime date, int durationSec, CallDiscardReason reason = default) => new()
        {
            MessageId = id,
            FromId = fromId,
            Date = date,
            Text = string.Empty,
            Call = new Call { Type = CallType.AudioCall, Duration = durationSec, DiscardReason = reason },
        };
}
