using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public sealed class GlobalAnalysisResultTests
{
    private const string OwnerId = "u1";

    private static (DialogAnalysisResult ChatA, DialogAnalysisResult ChatB) BuildTwoChats()
    {
        var usersA = new List<User>
        {
            new() { Id = OwnerId, FirstName = "Owner" },
            new() { Id = "u2", FirstName = "PeerA" },
        };
        var messagesA = new List<Message>
        {
            TestMessages.Text("a1", OwnerId, new DateTime(2021, 3, 1, 9, 15, 0), "alpha beta"),
            TestMessages.Text("a2", "u2", new DateTime(2021, 3, 1, 10, 30, 0), "gamma delta epsilon"),
            TestMessages.Text("a3", OwnerId, new DateTime(2021, 3, 2, 9, 45, 0), "hi"),
            TestMessages.Text("a4", "u2", new DateTime(2021, 3, 2, 21, 5, 0), "alpha alpha alpha"),
            TestMessages.Text("a5", OwnerId, new DateTime(2021, 3, 2, 22, 10, 0), "nice 😀"),
        };

        var usersB = new List<User>
        {
            new() { Id = OwnerId, FirstName = "Owner" },
            new() { Id = "u3", FirstName = "PeerB" },
        };
        var messagesB = new List<Message>
        {
            TestMessages.Text("b1", OwnerId, new DateTime(2021, 3, 2, 9, 20, 0), "zeta eta theta iota"),
            TestMessages.Text("b2", "u3", new DateTime(2021, 3, 3, 11, 0, 0), "kappa"),
            TestMessages.Text("b3", OwnerId, new DateTime(2021, 4, 5, 18, 30, 0), "beta gamma"),
            TestMessages.Text("b4", "u3", new DateTime(2021, 4, 5, 23, 55, 0), "cool 😀😀"),
            TestMessages.Text("b5", "u3", new DateTime(2021, 4, 6, 8, 5, 0), "longer message with several words here"),
        };

        return (Analyses.PrivateChat("a", "A", messagesA, usersA), Analyses.PrivateChat("b", "B", messagesB, usersB));
    }

    [Fact]
    public void CallAndVoiceTotals_AddBothKinds_OnASideAndOnTheMergedScope()
    {
        // Arrange
        var first = Summaries.Chat("1", 10) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 10,
                AudioCallsCount = 3,
                VideoCallsCount = 1,
                AudioCallsDurationSeconds = 120,
                VideoCallsDurationSeconds = 30,
                VoiceMessagesTotalDuration = TimeSpan.FromSeconds(45),
                VideoMessagesTotalDuration = TimeSpan.FromSeconds(15),
            },
        };
        var second = Summaries.Chat("2", 5) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 5,
                VideoCallsCount = 2,
                VideoCallsDurationSeconds = 50,
                VoiceMessagesTotalDuration = TimeSpan.FromSeconds(40),
            },
        };

        // Act
        var global = new GlobalAnalysisResult([first, second]);

        // Assert
        first.All.CallsCount.Should().Be(4);
        global.All.CallsCount.Should().Be(6);
        first.All.CallsDurationSeconds.Should().Be(150);
        first.All.VoiceAndVideoMessagesDuration.Should().Be(TimeSpan.FromMinutes(1));
        global.All.CallsDurationSeconds.Should().Be(200);
        global.All.VoiceAndVideoMessagesDuration.Should().Be(TimeSpan.FromSeconds(100));
    }

    [Fact]
    public void CallTime_OfAScopeWhoseAnsweredCallsKeptNoLength_IsUnknown_UntilAnotherChatKeepsOne()
    {
        // Arrange
        var unknown = Summaries.Chat("1", 10) with
        {
            Others = new ChatSummarySide { MessagesCount = 5, AudioCallsCount = 2, CompletedCallsCount = 1 },
        };
        var timed = Summaries.Chat("2", 10) with
        {
            Others = new ChatSummarySide
            {
                MessagesCount = 5,
                AudioCallsCount = 1,
                CompletedCallsCount = 1,
                TimedCallsCount = 1,
                AudioCallsDurationSeconds = 90,
            },
        };

        // Act
        var alone = new GlobalAnalysisResult([unknown]);
        var together = new GlobalAnalysisResult([unknown, timed]);

        // Assert
        alone.Partners.CallsDurationUnknown.Should().BeTrue();
        together.Partners.TimedCallsCount.Should().Be(1);
        together.Partners.CallsDurationUnknown.Should().BeFalse();
        together.Partners.CallsDurationSeconds.Should().Be(90);
    }

    [Theory]
    [InlineData(DialogKind.Private, true)]
    [InlineData(DialogKind.Group, false)]
    public void CountsCalls_OnlyForPrivateChats(DialogKind kind, bool countsCalls)
    {
        // Act & Assert
        ChatSummary.CountsCalls(kind).Should().Be(countsCalls);
    }

    [Theory]
    [InlineData(DialogKind.Private, true)]
    [InlineData(DialogKind.Group, false)]
    public void QuietWindow_ComesFromPrivateChatsOnly(DialogKind kind, bool hasQuietWindow)
    {
        // Arrange
        var thursday = new DateTime(2024, 2, 29);
        var chat = Summaries.Chat("a", kind: kind) with
        {
            OwnerDays =
            [
                new() { Day = thursday, FirstMinute = 600, LastMinute = 1100 },
                new() { Day = thursday.AddDays(1), FirstMinute = 480, LastMinute = 1000 },
            ],
        };

        // Act
        var global = new GlobalAnalysisResult([chat]);

        // Assert
        (global.QuietWindow.AllTime is not null).Should().Be(hasQuietWindow);
    }

    [Fact]
    public void MergeOfOne_ScopesEqualTheSummarySides()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(2);
        var analysis = Analyses.PrivateChat("solo", "Solo", messages, users);
        var summary = Summaries.Of(analysis, "g1");

        // Act
        var global = new GlobalAnalysisResult([summary]);

        // Assert
        using var _ = new AssertionScope();
        AssertScopeMatchesSide(global.Me, summary.Owner);
        AssertScopeMatchesSide(global.Partners, summary.Others);
        AssertScopeMatchesSide(global.All, summary.All);
    }

    [Fact]
    public void MergeOfOne_DerivedValuesMatchThePerDialogModule()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(2);
        var analysis = Analyses.PrivateChat("solo", "Solo", messages, users);
        var summary = Summaries.Of(analysis, "g1");

        var global = new GlobalAnalysisResult([summary]);
        var expected = analysis.UsersStatistics.Single(stats => stats.User is null).CountStatistics;

        // Act
        using var _ = new AssertionScope();

        // Assert
        global.All.MeanMessageLength.Should().Be(expected.MeanMessageLength);
        global.All.MedianMessageLength.Should().Be(expected.MedianMessageLength);
        global.All.VocabularyDiversity.Should().Be(expected.VocabularyDiversity);
    }

    [Fact]
    public void TwoChats_MergeReproducesTheConcatenatedCorpus()
    {
        // Arrange
        var (chatA, chatB) = BuildTwoChats();
        var summaryA = Summaries.Of(chatA, OwnerId);
        var summaryB = Summaries.Of(chatB, OwnerId);

        var global = Summaries.Result(summaryA, summaryB);

        var concatenated = chatA.Messages.Concat(chatB.Messages).ToList();
        var expectedAll = new CountStatistics(new MessagesCache(concatenated), new StatisticsConfiguration());
        var expectedMine = new CountStatistics(
            new MessagesCache(concatenated.Where(message => message.FromId == OwnerId).ToList()), new StatisticsConfiguration());

        using var _ = new AssertionScope();

        AssertScopeMatchesCounts(global.All, expectedAll);
        AssertScopeMatchesCounts(global.Me, expectedMine);

        var hourCounts = new int[24];

        // Act
        foreach (var message in concatenated)
            hourCounts[message.Date.Hour]++;

        // Assert
        global.All.HourCounts.Should().Equal(hourCounts);

        global.All.MessagesPerDay.Should().BeEquivalentTo(new[]
        {
            new ChatSummaryDailyCount { Date = new DateTime(2021, 3, 1), MessagesCount = 2 },
            new ChatSummaryDailyCount { Date = new DateTime(2021, 3, 2), MessagesCount = 4 },
            new ChatSummaryDailyCount { Date = new DateTime(2021, 3, 3), MessagesCount = 1 },
            new ChatSummaryDailyCount { Date = new DateTime(2021, 4, 5), MessagesCount = 2 },
            new ChatSummaryDailyCount { Date = new DateTime(2021, 4, 6), MessagesCount = 1 },
        }, options => options.WithStrictOrdering());

        global.All.MonthlyActivity.Should().BeEquivalentTo(new[]
        {
            new ChatSummaryMonthlyActivity { Year = 2021, Month = 3, MessagesCount = 7, CharsCount = 79 },
            new ChatSummaryMonthlyActivity { Year = 2021, Month = 4, MessagesCount = 3, CharsCount = 57 },
        }, options => options.WithStrictOrdering());

        global.All.WordCounts.GetValueOrDefault("alpha").Should().Be(4);
        global.All.WordCounts.GetValueOrDefault("beta").Should().Be(2);
        global.All.WordCounts.GetValueOrDefault("gamma").Should().Be(2);
        global.All.EmojiCounts.GetValueOrDefault("😀").Should().Be(3);

        global.CorpusStart.Should().Be(new DateTime(2021, 3, 1, 9, 15, 0));
        global.CorpusEnd.Should().Be(new DateTime(2021, 4, 6, 8, 5, 0));
    }

    [Fact]
    public void TwoChats_RecordsAndYearsReadOffTheMerge()
    {
        // Arrange
        var (chatA, chatB) = BuildTwoChats();
        var summaryA = Summaries.Of(chatA, OwnerId);
        var summaryB = Summaries.Of(chatB, OwnerId);

        var global = Summaries.Result(summaryA, summaryB);

        // Act
        using var _ = new AssertionScope();

        // Assert
        global.Records.BiggestMergedDay.Should().Be(
            new GlobalDayRecord { Date = new DateTime(2021, 3, 2), MessagesCount = 4 });
        global.Records.BiggestSingleChatDay.Should().Be(new GlobalChatDayRecord
        {
            Chat = new GlobalChatRef { DialogId = "a", DialogKind = DialogKind.Private, Name = "A" },
            Date = new DateTime(2021, 3, 2),
            MessagesCount = 3,
        });
        global.Records.TopWords.Should().Equal(new GlobalTopTokenRecord { Token = "alpha", Count = 4 });
        global.Records.TopEmoji.Should().Be(new GlobalTopTokenRecord { Token = "😀", Count = 3 });
        global.Records.BusiestHour.Should().Be(new GlobalBusiestHourRecord { Hour = 9, MessagesCount = 3 });
        global.Records.OldestChat.Should().Be(new GlobalOldestChatRecord
        {
            Chat = new GlobalChatRef { DialogId = "a", DialogKind = DialogKind.Private, Name = "A" },
            FirstMessageDate = new DateTime(2021, 3, 1, 9, 15, 0),
        });

        global.YearlyActivity.Should().BeEquivalentTo(new[]
        {
            new GlobalYearActivity { Year = 2021, MessagesCount = 10, CharsCount = 136 },
        });

        // Both chats total 5 messages in 2021 — the ordinal id tie-break elects "a".
        global.ChatsOfTheYear.Should().BeEquivalentTo(new[]
        {
            new ChatOfTheYearEntry
            {
                Year = 2021,
                Chat = new GlobalChatRef { DialogId = "a", DialogKind = DialogKind.Private, Name = "A" },
                MessagesCount = 5,
            },
        });
    }

    [Fact]
    public void MergeOrder_DoesNotChangeTheResult()
    {
        // Arrange
        var (chatA, chatB) = BuildTwoChats();
        var summaryA = Summaries.Of(chatA, OwnerId);
        var summaryB = Summaries.Of(chatB, OwnerId);
        var summaryC = Summaries.Chat("c", 3);

        var forward = new GlobalAnalysisResult([summaryA, summaryB, summaryC]);

        // Act
        var shuffled = new GlobalAnalysisResult([summaryC, summaryB, summaryA]);

        // Assert
        shuffled.Should().BeEquivalentTo(forward, options => options.WithStrictOrdering());
    }

    [Fact]
    public void YearlyActivity_FillsASilentYearWithZero_AndLeavesAPercentFromZeroUnset()
    {
        // Arrange — December 2021 and January 2023 only: the edge years stay as they are, 2022 is silent.
        var summary = Summaries.Chat("chat", 9) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 9,
                MonthlyActivity =
                [
                    new ChatSummaryMonthlyActivity { Year = 2021, Month = 12, MessagesCount = 2, CharsCount = 20 },
                    new ChatSummaryMonthlyActivity { Year = 2023, Month = 1, MessagesCount = 7, CharsCount = 70 },
                ],
            },
        };

        // Act
        var global = new GlobalAnalysisResult([summary]);

        // Assert
        global.YearlyActivity.Should().BeEquivalentTo(new[]
        {
            new GlobalYearActivity { Year = 2021, MessagesCount = 2, CharsCount = 20 },
            new GlobalYearActivity { Year = 2022, MessagesCount = 0, CharsCount = 0, MessagesDelta = -2, MessagesDeltaPercentage = -100 },
            new GlobalYearActivity { Year = 2023, MessagesCount = 7, CharsCount = 70, MessagesDelta = 7, MessagesDeltaPercentage = null },
        }, options => options.WithStrictOrdering());
    }

    [Fact]
    public void RankingFloor_ExcludesFromRankingsButKeepsTotals()
    {
        // Arrange
        var big = Summaries.Chat("big", 20) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 20,
                MonthlyActivity = [new ChatSummaryMonthlyActivity { Year = 2020, Month = 5, MessagesCount = 20 }],
            },
        };
        var medium = Summaries.Chat("medium", 15) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 15,
                MonthlyActivity = [new ChatSummaryMonthlyActivity { Year = 2020, Month = 6, MessagesCount = 15 }],
            },
        };
        var tiny = Summaries.Chat("tiny", 3) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 3,
                MonthlyActivity = [new ChatSummaryMonthlyActivity { Year = 2019, Month = 2, MessagesCount = 3 }],
            },
        };

        var global = new GlobalAnalysisResult([big, medium, tiny]);

        // Act
        using var _ = new AssertionScope();

        // Assert
        global.ChatRows.Select(row => row.Summary.DialogId).Should().Equal("big", "medium", "tiny");
        global.ChatRows.Select(row => row.IsBelowRankingFloor).Should().Equal(false, false, true);

        global.All.MessagesCount.Should().Be(38);
        global.ChatRows[0].GlobalMessagesSharePercentage.Should().BeApproximately(100.0 * 20 / 38, 1e-9);
        global.ChatRows[2].GlobalMessagesSharePercentage.Should().BeApproximately(100.0 * 3 / 38, 1e-9);

        // The floored chat's year keeps its merged totals but elects no chat of the year.
        global.YearlyActivity.Select(year => (year.Year, year.MessagesCount)).Should().Equal((2019, 3), (2020, 35));
        global.YearlyActivity[1].MessagesDelta.Should().Be(32);
        global.YearlyActivity[1].MessagesDeltaPercentage.Should().BeApproximately(100.0 * 32 / 3, 1e-9);
        global.YearlyActivity[0].MessagesDelta.Should().BeNull();
        global.ChatsOfTheYear.Should().BeEquivalentTo(new[]
        {
            new ChatOfTheYearEntry
            {
                Year = 2020,
                Chat = new GlobalChatRef { DialogId = "big", DialogKind = DialogKind.Private, Name = "big" },
                MessagesCount = 20,
            },
        });
    }

    [Fact]
    public void Records_BreakTiesByValueDateThenOrdinalChatId()
    {
        // Arrange
        var first = Summaries.Chat("a", 50) with
        {
            LongestMessageChars = 500,
            LongestMessagePreview = "from a",
            BiggestDayDate = new DateTime(2021, 3, 5),
            BiggestDayMessagesCount = 30,
            MostReactedMessageReactions = 7,
            MostReactedMessagePreview = "reacted a",
        };
        var second = Summaries.Chat("b", 50) with
        {
            LongestMessageChars = 500,
            LongestMessagePreview = "from b",
            BiggestDayDate = new DateTime(2020, 1, 1),
            BiggestDayMessagesCount = 30,
            LongestCallSeconds = 120,
            MostReactedMessageReactions = 7,
            MostReactedMessagePreview = "reacted b",
        };

        var global = new GlobalAnalysisResult([first, second]);

        // Act
        using var _ = new AssertionScope();

        // Assert
        global.Records.LongestMessage!.Chat.DialogId.Should().Be("a", "equal length falls back to the ordinal chat id");
        global.Records.BiggestSingleChatDay!.Chat.DialogId.Should().Be("b", "the earlier date outranks the ordinal id");
        global.Records.BiggestSingleChatDay.Date.Should().Be(new DateTime(2020, 1, 1));
        global.Records.LongestCall.Should().Be(new GlobalLongestCallRecord
        {
            Chat = new GlobalChatRef { DialogId = "b", DialogKind = DialogKind.Private, Name = "b" },
            Seconds = 120,
        });
        global.Records.MostReactedMessage!.Chat.DialogId.Should().Be("a");
    }

    [Fact]
    public void MergedStreak_SpansChatsNoSingleChatCovers()
    {
        // Arrange
        var first = Summaries.Chat("a", 6) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 6,
                MessagesPerDay =
                [
                    new ChatSummaryDailyCount { Date = new DateTime(2021, 1, 1), MessagesCount = 1 },
                    new ChatSummaryDailyCount { Date = new DateTime(2021, 1, 2), MessagesCount = 1 },
                    new ChatSummaryDailyCount { Date = new DateTime(2021, 1, 3), MessagesCount = 4 },
                ],
            },
            LongestStreakDays = 3,
            LongestStreakStart = new DateTime(2021, 1, 1),
            LongestStreakEnd = new DateTime(2021, 1, 3),
        };
        var second = Summaries.Chat("b", 5) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 5,
                MessagesPerDay =
                [
                    new ChatSummaryDailyCount { Date = new DateTime(2021, 1, 3), MessagesCount = 3 },
                    new ChatSummaryDailyCount { Date = new DateTime(2021, 1, 4), MessagesCount = 1 },
                    new ChatSummaryDailyCount { Date = new DateTime(2021, 1, 5), MessagesCount = 1 },
                ],
            },
            LongestStreakDays = 3,
            LongestStreakStart = new DateTime(2021, 1, 3),
            LongestStreakEnd = new DateTime(2021, 1, 5),
        };

        var global = new GlobalAnalysisResult([first, second]);

        // Act
        using var _ = new AssertionScope();

        // Assert
        global.Records.LongestMergedStreak.Should().Be(new GlobalStreakRecord
        {
            Days = 5,
            Start = new DateTime(2021, 1, 1),
            End = new DateTime(2021, 1, 5),
        });
        global.Records.BiggestMergedDay.Should().Be(
            new GlobalDayRecord { Date = new DateTime(2021, 1, 3), MessagesCount = 7 });

        // Equal 3-day chat streaks — the earlier start wins.
        global.Records.LongestSingleChatStreak!.Chat.DialogId.Should().Be("a");
        global.Records.LongestSingleChatStreak.Days.Should().Be(3);
    }

    [Fact]
    public void CurrentMergedStreak_IsTheTrailingRunEndingAtTheLastActiveDay()
    {
        // Arrange
        var chat = Summaries.Chat("a", 5) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 5,
                MessagesPerDay =
                [
                    new ChatSummaryDailyCount { Date = new DateTime(2021, 1, 1), MessagesCount = 1 },
                    // Gap before the trailing run — this earlier day never joins the current streak.
                    new ChatSummaryDailyCount { Date = new DateTime(2021, 1, 5), MessagesCount = 1 },
                    new ChatSummaryDailyCount { Date = new DateTime(2021, 1, 6), MessagesCount = 1 },
                    new ChatSummaryDailyCount { Date = new DateTime(2021, 1, 7), MessagesCount = 2 },
                ],
            },
        };

        // Act
        var global = new GlobalAnalysisResult([chat]);

        // Assert
        global.CurrentMergedStreak.Should().Be(new GlobalStreakRecord
        {
            Days = 3,
            Start = new DateTime(2021, 1, 5),
            End = new DateTime(2021, 1, 7),
        });
    }

    [Fact]
    public void CurrentMergedStreak_IsNullWithoutMessages()
    {
        // Act & Assert
        new GlobalAnalysisResult([]).CurrentMergedStreak.Should().BeNull();
    }

    [Fact]
    public void Recency_ClassifiesInStatisticsDaysToTheScopesLastActiveDay()
    {
        // Arrange
        var active = Summaries.LastActiveOn(Summaries.Chat("active", 40), new DateTime(2024, 12, 31));
        var boundary = Summaries.LastActiveOn(Summaries.Chat("boundary", 30), new DateTime(2024, 12, 1));
        var fading = Summaries.LastActiveOn(Summaries.Chat("fading", 20), new DateTime(2024, 11, 30));
        var dormant = Summaries.LastActiveOn(Summaries.Chat("dormant", 10), new DateTime(2024, 5, 1));

        // Act
        var global = new GlobalAnalysisResult([active, boundary, fading, dormant]);

        // Assert
        global.ChatRows.Select(row => row.DaysQuiet).Should().Equal(0, 30, 31, 244);
        global.ChatRows.Select(row => row.Recency).Should().Equal(
            RecencyClass.Active, RecencyClass.Active, RecencyClass.Fading, RecencyClass.Dormant);
    }

    [Fact]
    public void DaysQuiet_CountsStatisticsDays_NotTheHoursBetweenTheLastMessages()
    {
        // Arrange — 39 days and 11 hours between the moments, 40 between the days.
        var latest = Summaries.LastActiveOn(Summaries.Chat("latest", 20), new DateTime(2026, 12, 2, 10, 0, 0));
        var quiet = Summaries.LastActiveOn(Summaries.Chat("quiet", 10), new DateTime(2026, 10, 23, 23, 0, 0));

        // Act
        var global = new GlobalAnalysisResult([latest, quiet]);

        // Assert
        global.ChatRows.Single(row => row.Summary.DialogId == "quiet").DaysQuiet.Should().Be(40);
    }

    [Fact]
    public void DaysQuiet_IsNull_AndTheChatDormant_WithoutADayOfMessages()
    {
        // Act
        var global = new GlobalAnalysisResult([Summaries.LastActiveOn(Summaries.Chat("talking", 5), new DateTime(2024, 12, 31)), Summaries.Chat("empty")]);

        // Assert
        var empty = global.ChatRows.Single(row => row.Summary.DialogId == "empty");
        empty.DaysQuiet.Should().BeNull();
        empty.Recency.Should().Be(RecencyClass.Dormant);
    }

    [Fact]
    public void AttentionConcentration_MatchesTheKnownGiniValues()
    {
        // Arrange & Act
        var equal = new GlobalAnalysisResult(Enumerable.Range(1, 4)
            .Select(i => Summaries.Chat($"chat{i}", 10))
            .ToList());

        // Assert
        equal.AttentionGini.Should().Be(0);

        var concentrated = new GlobalAnalysisResult(
        [
            Summaries.Chat("silent1", 0),
            Summaries.Chat("silent2", 0),
            Summaries.Chat("silent3", 0),
            Summaries.Chat("loud", 12),
        ]);
        concentrated.AttentionGini.Should().BeApproximately(0.75, 1e-9);

        var single = new GlobalAnalysisResult([Summaries.Chat("only", 5)]);
        single.AttentionGini.Should().Be(0);
    }

    [Fact]
    public void IdenticalVocabularies_UnionIntoOneDictionary()
    {
        // Arrange
        ChatSummary WithWords(string id) => Summaries.Chat(id, 30) with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 30,
                WordCounts = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["alpha"] = 5,
                    ["beta"] = 3,
                    ["gamma"] = 1,
                },
            },
        };

        var global = new GlobalAnalysisResult([WithWords("one"), WithWords("two"), WithWords("three")]);

        // Act
        using var _ = new AssertionScope();

        // Assert
        global.All.WordCounts.Should().Equal(new Dictionary<string, int>
        {
            ["alpha"] = 15,
            ["beta"] = 9,
            ["gamma"] = 3,
        });
        global.Me.WordCounts.Should().BeEmpty();
        global.ChatRows.Should().HaveCount(3);
    }

    [Fact]
    public void EmptyInput_YieldsAValidEmptyResult()
    {
        // Arrange
        var global = new GlobalAnalysisResult([]);

        // Act
        using var _ = new AssertionScope();

        // Assert
        global.ChatRows.Should().BeEmpty();
        global.All.MessagesCount.Should().Be(0);
        global.All.MedianMessageLength.Should().BeNull();
        global.All.WordCounts.Should().BeEmpty();
        global.All.MessagesPerDay.Should().BeEmpty();
        global.AttentionGini.Should().Be(0);
        global.Records.Should().BeEquivalentTo(new GlobalRecords());
        global.YearlyActivity.Should().BeEmpty();
        global.ChatsOfTheYear.Should().BeEmpty();
        global.CorpusStart.Should().BeNull();
        global.CorpusEnd.Should().BeNull();
    }

    [Fact]
    public void MergeOfTwo_SumsEveryCounter()
    {
        // Arrange — every scalar counter gets its own value on each side, so a counter the merge skips reads as zero.
        var counters = typeof(ChatSummaryTotals).GetProperties()
            .Where(property => property.CanWrite)
            .Where(property => property.PropertyType == typeof(int) || property.PropertyType == typeof(long)
                || property.PropertyType == typeof(ByteSize) || property.PropertyType == typeof(TimeSpan))
            .ToList();
        var first = new ChatSummarySide { MediaCounts = NumberedMediaCounts(1) };
        var second = new ChatSummarySide { MediaCounts = NumberedMediaCounts(100) };
        for (int i = 0; i < counters.Count; i++)
        {
            counters[i].SetValue(first, CounterValue(counters[i].PropertyType, i + 1));
            counters[i].SetValue(second, CounterValue(counters[i].PropertyType, 100 * (i + 1)));
        }

        // Act
        var scope = GlobalScope.FromSides([first, second]);

        // Assert
        using var _ = new AssertionScope();
        counters.Should().HaveCountGreaterThan(20);
        for (int i = 0; i < counters.Count; i++)
            counters[i].GetValue(scope).Should().Be(CounterValue(counters[i].PropertyType, 101 * (i + 1)), counters[i].Name);
        scope.MediaCounts.ByType.Should().Equal(NumberedMediaCounts(101).ByType);
    }

    private static MediaCounts NumberedMediaCounts(int factor) => MediaCounts.Of(Enum.GetValues<MediaType>()
        .Where(MediaCounts.IsCounted)
        .Select((type, index) => (Type: type, Count: factor * (index + 1)))
        .ToDictionary(entry => entry.Type, entry => entry.Count));

    private static object CounterValue(Type type, int value) =>
        type == typeof(int) ? value
        : type == typeof(long) ? (long)value
        : type == typeof(ByteSize) ? new ByteSize(value)
        : TimeSpan.FromTicks(value);

    private static void AssertScopeMatchesSide(GlobalScope scope, ChatSummarySide side)
    {
        scope.MessagesCount.Should().Be(side.MessagesCount);
        scope.TextMessagesCount.Should().Be(side.TextMessagesCount);
        scope.WordsCount.Should().Be(side.WordsCount);
        scope.CharsCount.Should().Be(side.CharsCount);
        scope.LinesCount.Should().Be(side.LinesCount);
        scope.ForwardedMessagesCount.Should().Be(side.ForwardedMessagesCount);
        scope.MicroMessagesCount.Should().Be(side.MicroMessagesCount);
        scope.LongMessagesCount.Should().Be(side.LongMessagesCount);

        scope.MediaCounts.ByType.Should().BeEquivalentTo(side.MediaCounts.ByType);
        scope.TotalMediaCount.Should().Be(side.TotalMediaCount);
        scope.TotalMediaSize.Should().Be(side.TotalMediaSize);
        scope.LinksCount.Should().Be(side.LinksCount);

        scope.AudioCallsCount.Should().Be(side.AudioCallsCount);
        scope.VideoCallsCount.Should().Be(side.VideoCallsCount);
        scope.CompletedCallsCount.Should().Be(side.CompletedCallsCount);
        scope.MissedCallsCount.Should().Be(side.MissedCallsCount);
        scope.DeclinedCallsCount.Should().Be(side.DeclinedCallsCount);
        scope.AudioCallsDurationSeconds.Should().Be(side.AudioCallsDurationSeconds);
        scope.VideoCallsDurationSeconds.Should().Be(side.VideoCallsDurationSeconds);
        scope.TimedCallsCount.Should().Be(side.TimedCallsCount);

        scope.VoiceMessagesCount.Should().Be(side.VoiceMessagesCount);
        scope.VideoMessagesCount.Should().Be(side.VideoMessagesCount);
        scope.VoiceMessagesTotalDuration.Should().Be(side.VoiceMessagesTotalDuration);
        scope.VideoMessagesTotalDuration.Should().Be(side.VideoMessagesTotalDuration);

        scope.ReactionsReceivedCount.Should().Be(side.ReactionsReceivedCount);
        scope.EditedMessagesCount.Should().Be(side.EditedMessagesCount);
        scope.QuestionsCount.Should().Be(side.QuestionsCount);

        scope.MessageLengthHistogram.Should().Equal(side.MessageLengthHistogram);
        scope.WordLengthHistogram.Should().Equal(side.WordLengthHistogram);
        scope.HourCounts.Should().Equal(side.HourCounts);
        scope.WeekdayCounts.Should().Equal(side.WeekdayCounts);
        scope.HourWeekdayCounts.Should().Equal(side.HourWeekdayCounts);
        scope.MessagesPerDay.Should().BeEquivalentTo(side.MessagesPerDay, options => options.WithStrictOrdering());
        scope.MonthlyActivity.Should().BeEquivalentTo(side.MonthlyActivity, options => options.WithStrictOrdering());
        scope.EmojiCounts.Should().Equal(side.EmojiCounts);
        scope.WordCounts.Should().Equal(side.WordCounts);
        scope.ReactionCounts.Should().Equal(side.ReactionCounts);
    }

    private static void AssertScopeMatchesCounts(GlobalScope scope, CountStatistics expected)
    {
        scope.MessagesCount.Should().Be(expected.MessagesCount);
        scope.TextMessagesCount.Should().Be(expected.TextMessagesCount);
        scope.WordsCount.Should().Be(expected.WordsCount);
        scope.CharsCount.Should().Be(expected.CharsCount);
        scope.LinesCount.Should().Be(expected.LinesCount);
        scope.MicroMessagesCount.Should().Be(expected.MicroMessagesCount);
        scope.LongMessagesCount.Should().Be(expected.LongMessagesCount);

        scope.MeanMessageLength.Should().Be(expected.MeanMessageLength);
        scope.MedianMessageLength.Should().Be(expected.MedianMessageLength);
        scope.VocabularyDiversity.Should().Be(expected.VocabularyDiversity);
    }
}
