using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Diagnostics;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public sealed class ChatSummaryTests
{
    private const string OwnerId = "g1";

    private static readonly Lazy<DialogAnalysisResult> PrivateAnalysis = new(() =>
    {
        var (messages, users) = GroupConversation.Build(2);
        return Analyses.PrivateChat("private-2", "Private subject", messages, users);
    });

    private static readonly Lazy<DialogAnalysisResult> GroupAnalysis = new(() =>
    {
        var (messages, users) = GroupConversation.Build(10);
        return new DialogAnalysisResult("group-10", "Group subject", messages, users,
            new StatisticsConfiguration(), DialogKind.Group);
    });

    private static UserMessagesStatistics StatsOf(DialogAnalysisResult analysis, string userId) =>
        analysis.UsersStatistics.Single(stats => stats.User?.Id == userId);

    private static UserMessagesStatistics AllStatsOf(DialogAnalysisResult analysis) =>
        analysis.UsersStatistics.Single(stats => stats.User is null);

    [Theory]
    [InlineData(2, DialogKind.Private)]
    [InlineData(5, DialogKind.Group)]
    public void Summarize_IsTheSummaryOfTheAnalysisOfTheSameMessages(int userCount, DialogKind kind)
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(userCount, includeMentions: true, includeReactorIdentities: true);
        var configuration = new StatisticsConfiguration();
        var expected = Summaries.Of(new DialogAnalysisResult("chat", "Chat", messages, users, configuration, kind), OwnerId);

        // Act
        var summary = ChatSummaryBuilder.Summarize("chat", "Chat", messages, users, configuration, kind, OwnerId);

        // Assert
        summary.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Fact]
    public void PrivateSides_ScalarsReconcileWithPerUserModules()
    {
        // Arrange
        var analysis = PrivateAnalysis.Value;

        // Act
        var summary = Summaries.Of(analysis, OwnerId);

        // Assert
        using var _ = new AssertionScope();
        AssertSideScalarsMatch(summary.Owner, StatsOf(analysis, OwnerId));
        AssertSideScalarsMatch(summary.Others, StatsOf(analysis, "g2"));
        AssertSideScalarsMatch(summary.All, AllStatsOf(analysis));
    }

    [Fact]
    public void PrivateSides_AccumulatorsReconcileWithModules()
    {
        // Arrange
        var analysis = PrivateAnalysis.Value;

        // Act
        var summary = Summaries.Of(analysis, OwnerId);

        // Assert
        using var _ = new AssertionScope();
        AssertSideAccumulatorsReconcile(summary.Owner, StatsOf(analysis, OwnerId));
        AssertSideAccumulatorsReconcile(summary.Others, StatsOf(analysis, "g2"));
        AssertSideAccumulatorsReconcile(summary.All, AllStatsOf(analysis));
    }

    [Fact]
    public void FromAnalysis_MessagesNotInTimeOrder_SummarizeAsInTimeOrder()
    {
        // Arrange — an export lists messages as the device stored them, so one that arrived late stands after later ones.
        var (messages, users) = GroupConversation.Build(2);
        var outOfOrder = messages.Where((_, index) => index % 7 != 3).Concat(messages.Where((_, index) => index % 7 == 3)).ToList();

        // Act
        var inOrder = Summaries.Of(Analyses.PrivateChat("private-2", "Private subject", messages, users), OwnerId);
        var asListed = Summaries.Of(Analyses.PrivateChat("private-2", "Private subject", outOfOrder, users), OwnerId);

        // Assert
        asListed.Should().BeEquivalentTo(inOrder);
    }

    [Fact]
    public void PrivateChatLevel_ReconcilesWithModules()
    {
        // Arrange
        var analysis = PrivateAnalysis.Value;
        var summary = Summaries.Of(analysis, OwnerId);

        var allStats = AllStatsOf(analysis);
        var ownerStats = StatsOf(analysis, OwnerId);
        var peerStats = StatsOf(analysis, "g2");
        var dates = allStats.DateStatistics;

        // Act
        using var _ = new AssertionScope();

        // Assert
        summary.DialogId.Should().Be("private-2");
        summary.DialogKind.Should().Be(DialogKind.Private);
        summary.Name.Should().Be("Private subject");
        summary.LastMessageId.Should().Be(analysis.LastMessageId);
        summary.SchemaVersion.Should().Be(ChatSummary.CurrentSchemaVersion);
        summary.SettingsHash.Should().Be(StatisticsSettingsHash.Compute(analysis.Configuration));

        summary.FirstMessageDate.Should().Be(dates.FirstMessageDate);
        summary.LastMessageDate.Should().Be(dates.LastMessageDate);
        summary.ActiveDaysCount.Should().Be(dates.DaysWithMessages);
        summary.LongestStreakDays.Should().Be(dates.MaxPeriodWithMessages!.PeriodDuration);
        summary.LongestStreakStart.Should().Be(dates.MaxPeriodWithMessages.StartOfPeriod);
        summary.LongestStreakEnd.Should().Be(dates.MaxPeriodWithMessages.EndOfPeriod);

        summary.BalanceScore.Should().Be(analysis.Reciprocity.OverallBalanceScore);
        summary.OwnerInitiativeSharePercentage.Should().Be(
            analysis.InitiativeStatistics.UsersResults.Single(result => result.UserId == OwnerId).InitiativesPercentage);

        summary.OwnerTurnGapMedian.Should().Be(analysis.ResponseLatency.ResultByUserId[OwnerId].MedianResponse);
        summary.OthersTurnGapMedian.Should().Be(analysis.ResponseLatency.ResultByUserId["g2"].MedianResponse);

        summary.QuestionRatePercentage.Should().Be(allStats.QuestionStatistics.QuestionsPercentage);
        summary.OwnerPeerStyleSimilarity.Should().Be(StyleSimilarity.Between(ownerStats, peerStats)?.Score);

        var highlights = analysis.Highlights;
        summary.BiggestDayDate.Should().Be(highlights.BiggestDay!.Date);
        summary.BiggestDayMessagesCount.Should().Be(highlights.BiggestDay.MessagesCount);
        summary.LongestMessageChars.Should().Be(highlights.LongestMessage!.Chars);
        summary.LongestMessagePreview.Should().Be(highlights.LongestMessage.TextPreview);
        summary.LongestMessageIsOwner.Should().Be(highlights.LongestMessage.UserId == OwnerId);
        summary.LongestCallSeconds.Should().Be(highlights.LongestCallSeconds);
        summary.MostReactedMessageReactions.Should().Be(highlights.MostReactedMessage!.ReactionsCount);
        summary.MostReactedMessagePreview.Should().Be(highlights.MostReactedMessage.TextPreview);

        summary.ParticipantsCount.Should().BeNull();
        summary.OwnerMessagesRank.Should().BeNull();
        summary.GroupGini.Should().BeNull();
    }

    [Fact]
    public void PrivateChat_WithEnoughTextOnBothSides_CarriesThePairsStyleSimilarity()
    {
        // Arrange
        var (messages, users) = TextConversation.Build(140, 110);
        var analysis = Analyses.PrivateChat("text", "Text", messages, users);

        // Act
        var summary = Summaries.Of(analysis, "u1");

        // Assert
        var expected = StyleSimilarity.Between(StatsOf(analysis, "u1"), StatsOf(analysis, "u2"))!.Score;
        summary.OwnerPeerStyleSimilarity.Should().Be(expected);
        summary.OwnerPeerStyleSimilarity.Should().BeInRange(0, 1);
    }

    [Fact]
    public void PrivateChat_WithASideBelowTheTextThreshold_HasNoStyleSimilarity()
    {
        // Arrange
        var (messages, users) = TextConversation.Build(140, 99);
        var analysis = Analyses.PrivateChat("text", "Text", messages, users);

        // Act
        var summary = Summaries.Of(analysis, "u1");

        // Assert
        summary.OwnerPeerStyleSimilarity.Should().BeNull();
    }

    [Fact]
    public void GroupOthers_SumRealNonOwnerUsers_AndGroupColumnsFill()
    {
        // Arrange
        var analysis = GroupAnalysis.Value;
        var summary = Summaries.Of(analysis, OwnerId);

        var nonOwner = analysis.UsersStatistics
            .Where(stats => stats.User is not null && stats.User.Id != OwnerId)
            .ToList();

        // Act
        using var _ = new AssertionScope();

        // Assert
        summary.Others.MessagesCount.Should().Be(nonOwner.Sum(stats => stats.CountStatistics.MessagesCount));
        summary.Others.WordsCount.Should().Be(nonOwner.Sum(stats => stats.CountStatistics.WordsCount));
        summary.Others.ReactionsReceivedCount.Should().Be(nonOwner.Sum(stats => stats.Reactions.TotalReactions));
        summary.Others.QuestionsCount.Should().Be(nonOwner.Sum(stats => stats.QuestionStatistics.QuestionsCount));

        // Service messages are no one's message, so the whole is the two sides and nothing more.
        analysis.Messages.Should().Contain(message => string.IsNullOrEmpty(message.FromId));
        (summary.Owner.MessagesCount + summary.Others.MessagesCount).Should().Be(summary.All.MessagesCount);
        summary.All.MessagesPerDay.Sum(day => day.MessagesCount).Should().Be(summary.All.MessagesCount);

        summary.ParticipantsCount.Should().Be(
            analysis.UsersStatistics.Count(stats => stats.User is not null),
            "Participants is the very population the rank is computed over");
        summary.GroupGini.Should().Be(analysis.ParticipationConcentration.Gini);
        summary.OwnerPeerStyleSimilarity.Should().BeNull();

        var ownerStats = StatsOf(analysis, OwnerId);
        var allStats = AllStatsOf(analysis);
        summary.OwnerShareOfMessages.Should().BeApproximately(
            100.0 * ownerStats.CountStatistics.MessagesCount / allStats.CountStatistics.MessagesCount, 1e-9);

        int expectedRank = analysis.UsersStatistics
            .Where(stats => stats.User is not null)
            .OrderByDescending(stats => stats.CountStatistics.MessagesCount)
            .ThenBy(stats => stats.MemberId, StringComparer.Ordinal)
            .ToList()
            .FindIndex(stats => stats.MemberId == OwnerId) + 1;
        summary.OwnerMessagesRank.Should().Be(expectedRank);

        var otherTurnMedians = nonOwner
            .Select(stats => analysis.ResponseLatency.ResultByUserId.GetValueOrDefault(stats.MemberId)?.MedianResponse)
            .Where(median => median is not null)
            .Select(median => median!.Value)
            .ToList();
        otherTurnMedians.Should().NotBeEmpty();
        summary.OthersTurnGapMedian.Should().Be(otherTurnMedians.Median(median => median));
    }

    [Fact]
    public void GroupAuthors_TellABotFromAPerson()
    {
        // Arrange
        var start = new DateTime(2024, 3, 1, 10, 0, 0);
        List<Message> messages =
        [
            new() { MessageId = "1", FromId = "u1", Date = start, Text = "who is in?" },
            new() { MessageId = "2", FromId = "poll", Date = start.AddMinutes(1), Text = "vote here" },
            new() { MessageId = "3", FromId = "left", Date = start.AddMinutes(2), Text = "me" },
        ];
        List<User> users = [new() { Id = "u1", FirstName = "Owner" }, new() { Id = "poll", FirstName = "Poll bot", IsBot = true }];

        // Act
        var summary = Summaries.Of(new DialogAnalysisResult("bots", "Bots", messages, users, new StatisticsConfiguration(), DialogKind.Group), "u1");

        // Assert
        summary.Authors.Select(author => (author.Id, author.IsBot)).Should().BeEquivalentTo([("u1", false), ("poll", true), ("left", false)]);
    }

    [Fact]
    public void GroupOthers_TakeTheLanguagesOfTheirOwnTexts_WithoutForwardsAndLinks()
    {
        // Arrange
        const string English = "The weather is lovely today, so we should walk along the river before the evening comes.";
        const string Ukrainian = "Сьогодні чудова погода, тож давай прогуляємося вздовж річки, поки не настав вечір.";
        const string German = "Das Wetter ist heute wunderbar, also sollten wir vor dem Abend am Fluss spazieren gehen.";
        var start = new DateTime(2024, 3, 1, 10, 0, 0);
        var messages = new List<Message>();
        for (int index = 0; index < 6; index++)
        {
            var at = start.AddHours(index);
            messages.Add(new() { MessageId = $"{4 * index + 1}", FromId = "u1", Date = at, Text = German });
            messages.Add(new() { MessageId = $"{4 * index + 2}", FromId = "u2", Date = at.AddMinutes(1), Text = $"{English} https://example.com/das-wetter-ist-wunderbar" });
            messages.Add(new() { MessageId = $"{4 * index + 3}", FromId = "u3", Date = at.AddMinutes(2), Text = Ukrainian });
            messages.Add(new() { MessageId = $"{4 * index + 4}", FromId = "u2", Date = at.AddMinutes(3), Text = German, IsForwarded = true });
        }
        List<User> users = [new() { Id = "u1", FirstName = "Owner" }, new() { Id = "u2", FirstName = "Pat" }, new() { Id = "u3", FirstName = "Olena" }];
        var analysis = new DialogAnalysisResult("languages", "Languages", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var summary = Summaries.Of(analysis, "u1");

        // Assert
        summary.Others.Languages.Select(share => share.Language).Should().BeEquivalentTo(["English", "Ukrainian"]);
        summary.Others.Languages.Sum(share => share.Fraction).Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void OwnerShares_AndMeanLengths_AreReadOffTheSides()
    {
        // Arrange
        var summary = new ChatSummary
        {
            Owner = new ChatSummarySide { MessagesCount = 30, TextMessagesCount = 20, CharsCount = 600 },
            Others = new ChatSummarySide { MessagesCount = 60, TextMessagesCount = 40, CharsCount = 400 },
            All = new ChatSummarySide { MessagesCount = 100, TextMessagesCount = 60, CharsCount = 1_000 },
        };

        // Act
        using var _ = new AssertionScope();

        // Assert
        summary.OwnerShareOfMessages.Should().Be(30);
        summary.OwnerShareOfChars.Should().Be(60);
        summary.Owner.MeanMessageLength.Should().Be(30);
        summary.Others.MeanMessageLength.Should().Be(10);
    }

    [Fact]
    public void OwnerShares_AndMeanLength_HaveNoValue_WithoutMessagesOrText()
    {
        // Arrange
        var silentOwner = new ChatSummary { All = new ChatSummarySide { MessagesCount = 5 } };
        var empty = new ChatSummary();

        // Act
        using var _ = new AssertionScope();

        // Assert
        silentOwner.OwnerShareOfMessages.Should().Be(0, "an owner who never wrote still has a share of a chat with messages");
        silentOwner.OwnerShareOfChars.Should().BeNull();
        silentOwner.All.MeanMessageLength.Should().BeNull();
        empty.OwnerShareOfMessages.Should().BeNull();
    }

    [Fact]
    public void DeletedAccountAuthors_FoldIntoOthers()
    {
        // Arrange
        var users = new List<User>
        {
            new() { Id = "u1", FirstName = "Owner" },
            new() { Id = "u2", FirstName = "Peer" },
        };

        var messages = new List<Message>();
        var date = new DateTime(2024, 5, 1, 12, 0, 0);
        void Add(string fromId, int count)
        {
            for (int i = 0; i < count; i++)
            {
                messages.Add(new Message
                {
                    MessageId = $"m{messages.Count}",
                    FromId = fromId,
                    Date = date = date.AddMinutes(5),
                    Text = "hello there",
                });
            }
        }
        Add("u1", 3);
        Add("u2", 2);
        Add("ghost", 4);

        var analysis = Analyses.PrivateChat("d", "D", messages, users);

        // Act
        var summary = Summaries.Of(analysis, "u1");

        // Assert
        summary.Owner.MessagesCount.Should().Be(3);
        summary.Others.MessagesCount.Should().Be(6);
        summary.All.MessagesCount.Should().Be(9);
    }

    [Fact]
    public void ServiceOnlyCorpus_ProjectsEmptySidesWithoutThrowing()
    {
        // Arrange
        var messages = Enumerable.Range(0, 5)
            .Select(i => new Message
            {
                MessageId = $"s{i}",
                FromId = string.Empty,
                Date = new DateTime(2024, 1, 1).AddDays(i),
                Text = string.Empty,
            })
            .ToList();

        var analysis = new DialogAnalysisResult("42", "42", messages, [], new StatisticsConfiguration(), DialogKind.Group);
        var summary = Summaries.Of(analysis, "owner");

        // Act
        using var _ = new AssertionScope();

        // Assert
        summary.Owner.MessagesCount.Should().Be(0);
        summary.Others.MessagesCount.Should().Be(0);
        summary.All.MessagesCount.Should().Be(0);
        summary.All.MessagesPerDay.Should().BeEmpty();
        summary.All.TextMessagesCount.Should().Be(0);
        summary.All.WordCounts.Should().BeEmpty();
        summary.OwnerTurnGapMedian.Should().BeNull();
        summary.OthersTurnGapMedian.Should().BeNull();
        summary.OwnerInitiativeSharePercentage.Should().BeNull();
        summary.OwnerPeerStyleSimilarity.Should().BeNull();
        summary.OwnerMessagesRank.Should().BeNull();
        summary.QuestionRatePercentage.Should().BeNull();
        summary.LongestMessageChars.Should().BeNull();
        summary.LongestCallSeconds.Should().BeNull();
        summary.MostReactedMessageReactions.Should().BeNull();
    }

    [Fact]
    public void ASideWhoseAnsweredCallsKeptNoLength_HasAnUnknownCallTime_WhileTheWholeChatKnowsOne()
    {
        // Arrange
        var start = new DateTime(2025, 3, 1, 12, 0, 0);
        Message CallOf(string id, string from, int minutes, int seconds, CallDiscardReason reason) => new()
        {
            MessageId = id,
            FromId = from,
            Date = start.AddMinutes(minutes),
            Text = string.Empty,
            Call = new Call { Type = CallType.AudioCall, Duration = seconds, DiscardReason = reason },
        };
        List<Message> messages =
        [
            TestMessages.Text("1", OwnerId, start),
            TestMessages.Text("2", "g2", start.AddMinutes(1)),
            CallOf("3", OwnerId, 2, 300, CallDiscardReason.Hangup),
            CallOf("4", OwnerId, 20, 120, CallDiscardReason.Hangup),
            CallOf("5", "g2", 40, 0, CallDiscardReason.Answered),
        ];
        User[] users = [new() { Id = OwnerId, FirstName = "Owner" }, new() { Id = "g2", FirstName = "Partner" }];

        // Act
        var summary = Summaries.Of(Analyses.PrivateChat("calls", "Calls", messages, users), OwnerId);

        // Assert
        using var _ = new AssertionScope();
        summary.Owner.TimedCallsCount.Should().Be(2);
        summary.Owner.CallsDurationUnknown.Should().BeFalse();
        summary.Others.CompletedCallsCount.Should().Be(1);
        summary.Others.TimedCallsCount.Should().Be(0);
        summary.Others.CallsDurationUnknown.Should().BeTrue();
        summary.All.TimedCallsCount.Should().Be(2);
        summary.All.CallsDurationUnknown.Should().BeFalse();
    }

    [Fact]
    public void Projection_IsDeterministic()
    {
        // Arrange
        var analysis = PrivateAnalysis.Value;

        var first = Summaries.Of(analysis, OwnerId);

        // Act
        var second = Summaries.Of(analysis, OwnerId);

        // Assert
        second.Should().BeEquivalentTo(first);
    }

    [Fact]
    public void PrivateProjection_DoesNotDependOnWhoIsListedFirst()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(2);
        var unordered = Summaries.Of(PrivateAnalysis.Value, OwnerId);

        // Act
        var listed = users
            .Select(first => Summaries.Of(
                new DialogAnalysisResult("private-2", "Private subject", messages, users, new StatisticsConfiguration(),
                    DialogKind.Private, participantOrder: [first.Id]),
                OwnerId))
            .ToList();

        // Assert
        listed.Should().AllSatisfy(summary => summary.Should().BeEquivalentTo(unordered));
    }

    [Fact]
    public void MessagesPerDay_FollowsTheDayBoundary()
    {
        // Arrange — an evening talk that runs past midnight, then a daytime message.
        var evening = new DateTime(2024, 3, 1, 22, 0, 0);
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = evening, Text = "evening" },
            new() { MessageId = "2", FromId = "u2", Date = evening.AddHours(3), Text = "night" },
            new() { MessageId = "3", FromId = "u1", Date = evening.AddHours(14), Text = "noon" },
        };
        var users = new List<User> { new() { Id = "u1", FirstName = "Owner" }, new() { Id = "u2", FirstName = "Peer" } };

        // Act
        var withBoundary = SummaryWith(messages, users, DayBoundary.Default);
        var atMidnight = SummaryWith(messages, users, DayBoundary.Midnight);

        // Assert
        withBoundary.All.MessagesPerDay.Select(day => (day.Date, day.MessagesCount))
            .Should().Equal((new DateTime(2024, 3, 1), 2), (new DateTime(2024, 3, 2), 1));
        withBoundary.ActiveDaysCount.Should().Be(2);
        atMidnight.All.MessagesPerDay.Select(day => (day.Date, day.MessagesCount))
            .Should().Equal((new DateTime(2024, 3, 1), 1), (new DateTime(2024, 3, 2), 2));
        withBoundary.SettingsHash.Should().NotBe(atMidnight.SettingsHash);
    }

    [Fact]
    public void AChatEndingInAServiceLine_IsDatedByItsLastMessageByAPerson_OnTheLastDayItCounts()
    {
        // Arrange — the person's last message is past midnight, the service line a day later.
        var lastByAPerson = new DateTime(2024, 3, 2, 1, 30, 0);
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = lastByAPerson.AddHours(-5), Text = "evening" },
            new() { MessageId = "2", FromId = "u2", Date = lastByAPerson, Text = "night" },
            new() { MessageId = "3", FromId = string.Empty, Date = lastByAPerson.AddDays(1), Text = string.Empty },
        };
        var users = new List<User> { new() { Id = "u1", FirstName = "Owner" }, new() { Id = "u2", FirstName = "Peer" } };

        // Act
        var summary = SummaryWith(messages, users, DayBoundary.Default);

        // Assert
        summary.LastMessageDate.Should().Be(lastByAPerson);
        summary.All.MessagesPerDay[^1].Date.Should().Be(DayBoundary.Default.DayOf(summary.LastMessageDate));
    }

    [Fact]
    public void OwnerDays_FollowTheDayBoundary_InMinutesFromTheDaysStart()
    {
        // Arrange — the owner's 01:00 message still belongs to the evening before.
        var evening = new DateTime(2024, 3, 1, 22, 0, 0);
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = evening, Text = "evening" },
            new() { MessageId = "2", FromId = "u1", Date = evening.AddHours(3), Text = "night" },
            new() { MessageId = "3", FromId = "u2", Date = evening.AddHours(4), Text = "late" },
            new() { MessageId = "4", FromId = "u1", Date = evening.AddHours(14), Text = "noon" },
            new() { MessageId = "5", FromId = "u2", Date = evening.AddDays(2), Text = "peer only" },
        };
        var users = new List<User> { new() { Id = "u1", FirstName = "Owner" }, new() { Id = "u2", FirstName = "Peer" } };

        // Act
        var summary = SummaryWith(messages, users, DayBoundary.Default);

        // Assert
        summary.OwnerDays.Select(day => (day.Day, day.FirstMinute, day.LastMinute)).Should().Equal(
            (new DateTime(2024, 3, 1), 18 * 60, 21 * 60),
            (new DateTime(2024, 3, 2), 8 * 60, 8 * 60));
    }

    [Fact]
    public void LargeDialog_ProjectionCompletesQuickly()
    {
        // Arrange
        string[] pool =
        [
            "alpha", "beta", "gamma", "delta", "epsilon", "zeta", "theta", "lambda", "sigma", "omega",
            "morning", "evening", "coffee", "meeting", "project", "weekend", "travel", "music", "cinema", "dinner",
        ];

        const int messageCount = 22_000;
        var messages = new List<Message>(messageCount);
        var start = new DateTime(2020, 1, 1, 8, 0, 0);
        for (int i = 0; i < messageCount; i++)
        {
            messages.Add(new Message
            {
                MessageId = $"m{i}",
                FromId = i % 2 == 0 ? "u1" : "u2",
                Date = start.AddMinutes(i * 7L),
                Text = $"{pool[i % pool.Length]} {pool[(i * 3 + 1) % pool.Length]} and {pool[(i * 7 + 2) % pool.Length]}",
            });
        }
        var users = new List<User>
        {
            new() { Id = "u1", FirstName = "Owner" },
            new() { Id = "u2", FirstName = "Peer" },
        };
        var analysis = Analyses.PrivateChat("big", "Big", messages, users);

        var stopwatch = Stopwatch.StartNew();
        var summary = Summaries.Of(analysis, "u1");

        // Act
        stopwatch.Stop();

        // Assert
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
        summary.All.MessagesCount.Should().Be(messageCount);
        summary.All.WordCounts.Values.Sum().Should().Be(AllStatsOf(analysis).CountStatistics.WordsCount);
    }

    [Fact]
    public void Build_CountsALinkToAnInternationalDomain_AndLeavesItsWordsOut()
    {
        // Arrange
        var start = new DateTime(2024, 3, 1, 10, 0, 0);
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = start, Text = "дивись https://приклад.укр сьогодні" },
            new() { MessageId = "2", FromId = "u2", Date = start.AddMinutes(5), Text = "і https://example.com теж" },
        };
        var users = new List<User>
        {
            new() { Id = "u1", FirstName = "Owner" },
            new() { Id = "u2", FirstName = "Peer" },
        };

        // Act
        var summary = Summaries.Of(Analyses.PrivateChat("idn", "Idn", messages, users), "u1");

        // Assert
        summary.Owner.LinksCount.Should().Be(1);
        summary.All.LinksCount.Should().Be(2);
        summary.All.WordCounts.Keys.Should().Contain("сьогодні").And.NotContain(["приклад", "укр", "https", "example"]);
    }

    private static void AssertSideScalarsMatch(ChatSummarySide side, params UserMessagesStatistics[] stats)
    {
        side.MessagesCount.Should().Be(stats.Sum(s => s.CountStatistics.MessagesCount));
        side.TextMessagesCount.Should().Be(stats.Sum(s => s.CountStatistics.TextMessagesCount));
        side.WordsCount.Should().Be(stats.Sum(s => s.CountStatistics.WordsCount));
        side.CharsCount.Should().Be(stats.Sum(s => s.CountStatistics.CharsCount));
        side.LinesCount.Should().Be(stats.Sum(s => s.CountStatistics.LinesCount));
        side.ForwardedMessagesCount.Should().Be(stats.Sum(s => s.CountStatistics.ForwardedMessagesCount));
        side.MicroMessagesCount.Should().Be(stats.Sum(s => s.CountStatistics.MicroMessagesCount));
        side.LongMessagesCount.Should().Be(stats.Sum(s => s.CountStatistics.LongMessagesCount));

        foreach (var type in Enum.GetValues<MediaType>().Where(MediaCounts.IsCounted))
            side.MediaCounts[type].Should().Be(stats.Sum(s => s.MediaStatistics.Counts[type]), type.ToString());
        side.TotalMediaCount.Should().Be(stats.Sum(s => s.MediaStatistics.TotalMediaCount));
        side.TotalMediaSize.Bytes.Should().Be(stats.Sum(s => s.MediaStatistics.TotalMediaSize.Bytes));
        side.LinksCount.Should().Be(stats.Sum(s => s.MediaStatistics.LinksCount));

        side.AudioCallsCount.Should().Be(stats.Sum(s => s.CallStatistics.AudioCallsCount));
        side.VideoCallsCount.Should().Be(stats.Sum(s => s.CallStatistics.VideoCallsCount));
        side.CompletedCallsCount.Should().Be(stats.Sum(s => s.CallStatistics.CompletedCallsCount));
        side.MissedCallsCount.Should().Be(stats.Sum(s => s.CallStatistics.MissedCallsCount));
        side.DeclinedCallsCount.Should().Be(stats.Sum(s => s.CallStatistics.DeclinedCallsCount));
        side.AudioCallsDurationSeconds.Should().Be(stats.Sum(s => s.CallStatistics.AudioCallsDurationSeconds));
        side.VideoCallsDurationSeconds.Should().Be(stats.Sum(s => s.CallStatistics.VideoCallsDurationSeconds));
        side.TimedCallsCount.Should().Be(stats.Sum(s => s.CallStatistics.TimedCallsCount));

        side.VoiceMessagesCount.Should().Be(stats.Sum(s => s.VoiceMessageAnalysis.VoiceMessagesCount));
        side.VideoMessagesCount.Should().Be(stats.Sum(s => s.VoiceMessageAnalysis.VideoMessagesCount));
        side.VoiceMessagesTotalDuration.Should().Be(
            TimeSpan.FromTicks(stats.Sum(s => s.VoiceMessageAnalysis.VoiceMessagesTotalDuration.Ticks)));
        side.VideoMessagesTotalDuration.Should().Be(
            TimeSpan.FromTicks(stats.Sum(s => s.VoiceMessageAnalysis.VideoMessagesTotalDuration.Ticks)));

        side.ReactionsReceivedCount.Should().Be(stats.Sum(s => s.Reactions.TotalReactions));
        side.EditedMessagesCount.Should().Be(stats.Sum(s => s.Edits.EditedMessagesCount));
        side.QuestionsCount.Should().Be(stats.Sum(s => s.QuestionStatistics.QuestionsCount));
    }

    private static void AssertSideAccumulatorsReconcile(ChatSummarySide side, UserMessagesStatistics stats)
    {
        var count = stats.CountStatistics;

        side.MessageLengthHistogram.Values.Sum().Should().Be(count.TextMessagesCount);
        if (count.TextMessagesCount > 0)
            HistogramStatistics.Median(side.MessageLengthHistogram, count.TextMessagesCount).Should().Be(count.MedianMessageLength);

        side.WordLengthHistogram.Values.Sum().Should().Be(count.WordsCount);

        side.HourCounts.Should().Equal(stats.DateStatistics.GroupedByHours.Select(stat => stat.MessagesCount));
        side.WeekdayCounts.Should().Equal(stats.DateStatistics.GroupedByDays);
        side.HourWeekdayCounts.Should().Equal(stats.DateStatistics.GroupedByDaysAndHours.Select(stat => stat.MessagesCount));

        side.MessagesPerDay.Count.Should().Be(stats.DateStatistics.DaysWithMessages);
        side.MessagesPerDay.Sum(day => day.MessagesCount).Should().Be(count.MessagesCount);
        side.MessagesPerDay.Should().BeInAscendingOrder(day => day.Date);

        side.MonthlyActivity.Sum(month => month.MessagesCount).Should().Be(count.MessagesCount);
        side.MonthlyActivity.Sum(month => month.CharsCount).Should().Be(count.CharsCount);

        side.WordCounts.Values.Sum().Should().Be(count.WordsCount);
        side.WordCounts.Count.Should().Be(count.VocabularyDiversity);
        foreach (var word in stats.WordsStatistics.WordsCounts)
            side.WordCounts.GetValueOrDefault(word.Word).Should().Be(word.Count);

        side.EmojiCounts.Values.Sum().Should().Be(stats.WordsStatistics.TotalEmojiOccurrences);
        foreach (var emoji in stats.WordsStatistics.EmojisCounts)
            side.EmojiCounts.GetValueOrDefault(emoji.Emoji).Should().Be(emoji.Count);

        side.ReactionCounts.Values.Sum().Should().Be(stats.Reactions.TotalReactions);
    }

    private static ChatSummary SummaryWith(List<Message> messages, List<User> users, DayBoundary dayBoundary) =>
        Summaries.Of(
            new DialogAnalysisResult("boundary", "Boundary", messages, users,
                new StatisticsConfiguration { DayBoundary = dayBoundary }, DialogKind.Private),
            "u1");
}
