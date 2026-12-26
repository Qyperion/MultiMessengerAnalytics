using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalRelationshipsViewTests
{
    // A chat named after its own id is a private chat with a name-less partner, shown "No name · id".
    private static string IdOf(string name) => $"{name}-id";

    private static ChatSummary Chat(
        string id,
        int messages = 10,
        DialogKind kind = DialogKind.Private,
        DateTime? first = null,
        DateTime? last = null,
        double balance = 0,
        double? initiative = null,
        TimeSpan? ownerGap = null,
        TimeSpan? othersGap = null,
        double? styleSimilarity = null,
        double? burstiness = null,
        ChatSummarySide? owner = null,
        params (int Year, int Month, int Count)[] monthly) => Summaries.Chat(IdOf(id), kind: kind, first: first, last: last) with
        {
            Name = id,
            Owner = owner ?? new ChatSummarySide(),
            All = new ChatSummarySide
            {
                MessagesCount = messages,
                MonthlyActivity = monthly
                    .Select(month => new ChatSummaryMonthlyActivity { Year = month.Year, Month = month.Month, MessagesCount = month.Count })
                    .ToList(),
                MessagesPerDay = last is { } lastMessage ? [new ChatSummaryDailyCount { Date = lastMessage.Date, MessagesCount = messages }] : [],
            },
            BalanceScore = balance,
            OwnerInitiativeSharePercentage = initiative,
            OwnerTurnGapMedian = ownerGap,
            OthersTurnGapMedian = othersGap,
            OwnerPeerStyleSimilarity = styleSimilarity,
            BurstinessWithinDay = burstiness,
        };

    private static GlobalStatisticsOptions Floors(int floor) => new() { MinMessagesPerChat = floor, MinMessagesPerLeague = floor };

    private static GlobalRelationshipsView View(int floor, params ChatSummary[] summaries) =>
        new(new GlobalAnalysisResult(summaries, Floors(floor)), DialogKind.Private);

    private static GlobalPresentationContext Presentation(int floor, params ChatSummary[] summaries) =>
        new(new GlobalAnalysisResult(summaries, Floors(floor)));

    [Fact]
    public void Lifecycle_CountsNewChatsAndGoneQuietPerYear()
    {
        // Arrange
        var active = Chat("active", first: new DateTime(2020, 6, 1), last: new DateTime(2024, 12, 31));
        var quiet2021 = Chat("q21", first: new DateTime(2021, 3, 1), last: new DateTime(2021, 8, 1));
        var quiet2022 = Chat("q22", first: new DateTime(2022, 1, 1), last: new DateTime(2022, 2, 1));

        // Act
        var lifecycle = View(1, active, quiet2021, quiet2022).Lifecycle;

        // Assert
        lifecycle.Should().Equal(
            new LifecycleYearRow(2020, 1, 0),
            new LifecycleYearRow(2021, 1, 1),
            new LifecycleYearRow(2022, 1, 1),
            new LifecycleYearRow(2023, 0, 0),
            new LifecycleYearRow(2024, 0, 0));
    }

    [Fact]
    public void RecencySlices_ClassifyChatsAgainstTheCorpusEnd_DroppingEmptyClasses()
    {
        // Arrange
        var active = Chat("active", last: new DateTime(2024, 12, 31));
        var dormantA = Chat("da", last: new DateTime(2021, 8, 1));
        var dormantB = Chat("db", last: new DateTime(2022, 2, 1));

        // Act
        var view = View(1, active, dormantA, dormantB);

        // Assert
        view.RecencySlices.Should().Equal(
            new RelationshipRecencySlice(RecencyClass.Active, 1),
            new RelationshipRecencySlice(RecencyClass.Dormant, 2));
        view.QuietChats.Should().OnlyContain(row => row.Recency == RecencyClass.Dormant);
    }

    [Fact]
    public void QuietChats_ListTheMostRecentlySilentFirst_AndTieBreakByName()
    {
        // Arrange
        var active = Chat("active", last: new DateTime(2024, 12, 31));
        var longAgo = Chat("long ago", last: new DateTime(2019, 3, 1));
        var lately = Chat("lately", last: new DateTime(2024, 6, 1));
        var sameDayB = Chat("b", last: new DateTime(2022, 2, 1));
        var sameDayA = Chat("a", last: new DateTime(2022, 2, 1));

        // Act
        var view = View(1, active, longAgo, lately, sameDayB, sameDayA);

        // Assert
        view.QuietChats.Select(row => row.Name).Should().Equal("lately", "a", "b", "long ago");
        view.QuietChats.Select(row => row.DaysQuiet).Should().BeInAscendingOrder();
    }

    [Fact]
    public void ChatOfTheYear_ElectsTheWinnerWithRunnerUpContext()
    {
        // Arrange
        var x = Chat("X", messages: 130, monthly: [(2022, 1, 30), (2023, 1, 100)]);
        var y = Chat("Y", messages: 60, monthly: [(2023, 1, 60)]);

        var rows = View(1, x, y).ChatsOfTheYear;

        // Act
        var y2022 = rows.Single(row => row.Year == 2022);

        // Assert
        y2022.WinnerName.Should().Be("X");
        y2022.RunnerUpName.Should().BeNull();

        var y2023 = rows.Single(row => row.Year == 2023);
        y2023.WinnerName.Should().Be("X");
        y2023.WinnerMessages.Should().Be(100);
        y2023.RunnerUpName.Should().Be("Y");
        y2023.RunnerUpMessages.Should().Be(60);
    }

    [Fact]
    public void BalanceLeagues_RankBothEnds_AndDropFlooredChats()
    {
        // Arrange & Act
        var high = Chat("high", messages: 50, balance: 0.9);
        var low = Chat("low", messages: 50, balance: 0.3);
        var floored = Chat("floored", messages: 1, balance: 0.99);
        var view = View(10, high, low, floored);
        var presentation = Presentation(10, high, low, floored);

        var mostBalanced = view.BalanceLeagues[0];

        // Assert
        presentation.BuildChatBreakdown(mostBalanced.Key, mostBalanced.Metric, mostBalanced.Columns, topK: 10)
            .NamedRows.Select(row => row.Name).Should().Equal("high", "low");

        var mostOneSided = view.BalanceLeagues[1];
        presentation.BuildChatBreakdown(mostOneSided.Key, mostOneSided.Metric, mostOneSided.Columns, topK: 10)
            .NamedRows.Select(row => row.Name).Should().Equal("low", "high");
    }

    [Fact]
    public void BalanceLeagues_ChartInPercent_AndEachHalfNamesTheMetricItShows()
    {
        // Arrange
        var high = Chat("high", messages: 50, balance: 0.9);
        var low = Chat("low", messages: 50, balance: 0.3);
        var view = View(1, high, low);
        var presentation = Presentation(1, high, low);
        var mostBalanced = view.BalanceLeagues[0];
        var mostOneSided = view.BalanceLeagues[1];

        // Act
        var balanced = presentation.BuildChatBreakdown(mostBalanced.Key, mostBalanced.Metric, mostBalanced.Columns, topK: 10);
        var oneSided = presentation.BuildChatBreakdown(mostOneSided.Key, mostOneSided.Metric, mostOneSided.Columns, topK: 10);

        // Assert
        balanced.ColumnTitles.Should().Equal("Balance", "Messages");
        balanced.NamedRows.Select(row => row.BarValue).Should().Equal([90, 30], (actual, expected) => Math.Abs(actual - expected) < 1e-9);
        balanced.NamedRows[0].Cells.Should().Equal(NumberFormat.Percent(0.9), NumberFormat.Integer(50));

        oneSided.ColumnTitles.Should().Equal("One-sidedness", "Messages");
        oneSided.NamedRows.Select(row => row.BarValue).Should().Equal([70, 10], (actual, expected) => Math.Abs(actual - expected) < 1e-9);
        oneSided.NamedRows[0].Cells.Should().Equal(NumberFormat.Percent(0.7), NumberFormat.Integer(50));
    }

    [Fact]
    public void InitiativeLeagues_RankBothDirections_AndDropChatsWithoutInitiative()
    {
        // Arrange & Act
        var mine = Chat("mine", messages: 50, initiative: 80);
        var theirs = Chat("theirs", messages: 50, initiative: 20);
        var unknown = Chat("unknown", messages: 50, initiative: null);
        var view = View(1, mine, theirs, unknown);
        var presentation = Presentation(1, mine, theirs, unknown);

        var iStart = view.InitiativeLeagues[0];

        // Assert
        presentation.BuildChatBreakdown(iStart.Key, iStart.Metric, iStart.Columns, topK: 10)
            .NamedRows.Select(row => row.Name).Should().Equal("mine", "theirs");

        var theyStart = view.InitiativeLeagues[1];
        presentation.BuildChatBreakdown(theyStart.Key, theyStart.Metric, theyStart.Columns, topK: 10)
            .NamedRows.Select(row => row.Name).Should().Equal("theirs", "mine");
    }

    [Fact]
    public void InitiativeLeagues_NameThePartnersSide()
    {
        // Act
        var league = new GlobalRelationshipsView(new GlobalAnalysisResult([]), DialogKind.Private).InitiativeLeagues[1];

        // Assert
        league.Title.Should().Be("Who writes to me first");
        league.Columns.Select(column => column.Title).Should().Equal("Partner initiative", "Messages");
    }

    [Fact]
    public void InitiativeLeagues_OfGroups_RankOnlyWhereIWriteFirst()
    {
        // Act
        var leagues = new GlobalRelationshipsView(new GlobalAnalysisResult([]), DialogKind.Group).InitiativeLeagues;

        // Assert
        leagues.Select(league => league.Title).Should().Equal("Where I write first");
    }

    [Fact]
    public void InitiativeLeagues_EachHalfShowsTheInitiativeItRanks_IncludingTheOthersRow()
    {
        // Arrange
        var first = Chat("first", messages: 50, initiative: 10);
        var second = Chat("second", messages: 50, initiative: 30);
        var tailA = Chat("tailA", messages: 50, initiative: 40);
        var tailB = Chat("tailB", messages: 50, initiative: 60);
        var view = View(1, first, second, tailA, tailB);
        var presentation = Presentation(1, first, second, tailA, tailB);
        var mine = view.InitiativeLeagues[0];
        var theirs = view.InitiativeLeagues[1];

        // Act
        var mineBreakdown = presentation.BuildChatBreakdown(mine.Key, mine.Metric, mine.Columns, topK: 2);
        var theirsBreakdown = presentation.BuildChatBreakdown(theirs.Key, theirs.Metric, theirs.Columns, topK: 2);

        // Assert
        mineBreakdown.ColumnTitles.Should().Equal("My initiative", "Messages");
        mineBreakdown.NamedRows[0].Cells.Should().Equal(NumberFormat.PercentValue(60), NumberFormat.Integer(50));

        theirsBreakdown.ColumnTitles.Should().Equal("Partner initiative", "Messages");
        theirsBreakdown.NamedRows.Select(row => row.Name).Should().Equal("first", "second");
        theirsBreakdown.NamedRows.Select(row => row.Cells[0])
            .Should().Equal(NumberFormat.PercentValue(90), NumberFormat.PercentValue(70));
        theirsBreakdown.Rows.Single(row => row.IsOthers).Cells.Should().Equal(NumberFormat.PercentValue(50), NumberFormat.Integer(100));
    }

    [Fact]
    public void ResponseLeague_RanksFastestFirst_WithBelowFloorChatsShownAsDashLast()
    {
        // Arrange
        var fast = Chat("fast", messages: 50, ownerGap: TimeSpan.FromMinutes(1));
        var slow = Chat("slow", messages: 50, ownerGap: TimeSpan.FromMinutes(10));
        var untimed = Chat("untimed", messages: 50, ownerGap: null);

        // Act
        var view = View(1, fast, slow, untimed);

        // Assert
        view.HasResponseData.Should().BeTrue();
        view.IAnswerFastest.Select(entry => entry.Name).Should().Equal("fast", "slow", "untimed");
        view.IAnswerFastest.Select(entry => entry.Rank).Should().Equal(1, 2, 3);
        view.IAnswerFastest[0].Median.Should().Be(TimeSpan.FromMinutes(1));
        view.IAnswerFastest[^1].Median.Should().BeNull();
    }

    [Fact]
    public void ResponseLeague_CarriesEachChatsMessages()
    {
        // Arrange
        var fast = Chat("fast", messages: 120, ownerGap: TimeSpan.FromMinutes(1));
        var slow = Chat("slow", messages: 300, ownerGap: TimeSpan.FromMinutes(10));

        // Act
        var view = View(1, fast, slow);

        // Assert
        view.IAnswerFastest.Select(entry => entry.MessagesCount).Should().Equal(120, 300);
    }

    [Fact]
    public void Leagues_LeaveOutChatsUnderTheLeagueFloor_WhileTheRankingsKeepThem()
    {
        // Arrange
        var steady = Chat("steady", messages: 400, balance: 0.6, initiative: 50, ownerGap: TimeSpan.FromMinutes(5),
            othersGap: TimeSpan.FromMinutes(5), styleSimilarity: 0.5, monthly: [(2024, 1, 400)]);
        var brief = Chat("brief", messages: 40, balance: 1.0, initiative: 90, ownerGap: TimeSpan.FromSeconds(10),
            othersGap: TimeSpan.FromSeconds(10), styleSimilarity: 0.9, monthly: [(2024, 1, 40)]);
        var result = new GlobalAnalysisResult([steady, brief], new GlobalStatisticsOptions { MinMessagesPerChat = 10 });

        // Act
        var view = new GlobalRelationshipsView(result, DialogKind.Private);
        var presentation = new GlobalPresentationContext(result);

        // Assert
        view.LeagueFloor.Should().Be(StatisticsConstants.Global.DefaultMinMessagesPerLeague);
        ChatLeague[] leagues = [.. view.BalanceLeagues, .. view.InitiativeLeagues, view.StyleMirroringLeague];
        foreach (var league in leagues)
        {
            presentation.BuildChatBreakdown(league.Key, league.Metric, league.Columns, topK: 10)
                .NamedRows.Select(row => row.Name).Should().Equal(["steady"], league.Title);
        }

        view.IAnswerFastest.Select(entry => entry.Name).Should().Equal("steady");
        view.TheyAnswerFastest.Select(entry => entry.Name).Should().Equal("steady");
        result.ChatRows.Should().OnlyContain(row => !row.IsBelowRankingFloor);
        view.ChatsOfTheYear.Single().RunnerUpName.Should().Be("brief");
    }

    [Fact]
    public void LeagueFloor_IsTheHigherOfTheTwoFloors()
    {
        // Act
        var view = new GlobalRelationshipsView(new GlobalAnalysisResult(
            [], new GlobalStatisticsOptions { MinMessagesPerChat = 200, MinMessagesPerLeague = 50 }), DialogKind.Private);

        // Assert
        view.LeagueFloor.Should().Be(200);
    }

    [Fact]
    public void StyleMirroring_IsHiddenForGroups_AndRankedForPrivateChats()
    {
        // Arrange & Act
        var groupA = Chat("ga", kind: DialogKind.Group, styleSimilarity: null);
        var groupB = Chat("gb", kind: DialogKind.Group, styleSimilarity: null);

        // Assert
        View(1, groupA, groupB).HasStyleMirroring.Should().BeFalse();

        var alike = Chat("alike", messages: 50, styleSimilarity: 0.9);
        var different = Chat("different", messages: 50, styleSimilarity: 0.2);
        var view = View(1, alike, different);
        var presentation = Presentation(1, alike, different);

        view.HasStyleMirroring.Should().BeTrue();
        presentation.BuildChatBreakdown(view.StyleMirroringLeague.Key, view.StyleMirroringLeague.Metric,
                view.StyleMirroringLeague.Columns, topK: 10)
            .NamedRows.Select(row => row.Name).Should().Equal("alike", "different");
    }

    [Fact]
    public void LanguageMap_ListsOwnerMix_AndTextWeightsTheGlobalSplit()
    {
        // Arrange & Act
        var mixed = Chat("mixed", messages: 50, owner: new ChatSummarySide
        {
            TextMessagesCount = 100,
            Languages = [new("en", 0.8), new("uk", 0.2)],
        });
        var ukrainian = Chat("ukrainian", messages: 50, owner: new ChatSummarySide
        {
            TextMessagesCount = 100,
            Languages = [new("uk", 1.0)],
        });
        var wordless = Chat("wordless", messages: 50, owner: new ChatSummarySide());

        var view = View(1, mixed, ukrainian, wordless);

        // Assert
        view.LanguageMap.Select(row => row.Name).Should().BeEquivalentTo("mixed", "ukrainian");
        // en = 0.8*100 = 80, uk = 0.2*100 + 1.0*100 = 120, total 200.
        view.GlobalLanguageSplit[0].Language.Should().Be("uk");
        view.GlobalLanguageSplit[0].Share.Should().BeApproximately(60, 1e-9);
        view.GlobalLanguageSplit[1].Language.Should().Be("en");
        view.GlobalLanguageSplit[1].Share.Should().BeApproximately(40, 1e-9);
    }

    [Fact]
    public void LanguageMap_LeavesOutALanguageOfAFewMessages_AndAChatWithNoOtherLanguage()
    {
        // Arrange — 1.5 % of 18 text messages is a third of one; the short chat's two messages name no language.
        var mixed = Chat("mixed", messages: 50, owner: new ChatSummarySide
        {
            TextMessagesCount = 18,
            Languages = [new("ru", 0.95), new("co", 0.015)],
        });
        var shortChat = Chat("short", messages: 5, owner: new ChatSummarySide
        {
            TextMessagesCount = 2,
            Languages = [new("uk", 1.0)],
        });

        // Act
        var view = View(1, mixed, shortChat);

        // Assert
        using var _ = new AssertionScope();
        view.LanguageMap.Should().ContainSingle().Which.Languages.Select(share => share.Language).Should().Equal("ru");
        view.GlobalLanguageSplit.Select(slice => slice.Language).Should().Equal("ru", DetectedLanguageRows.OtherName);
    }

    [Fact]
    public void LanguageMap_LeavesOutLanguagesUnderOnePercent_AndTheSplitFoldsThemIntoOther()
    {
        // Arrange — a stray "mt" guess on half a percent of the text; "noise", of eight messages, detected nothing else.
        var mixed = Chat("mixed", messages: 50, owner: new ChatSummarySide
        {
            TextMessagesCount = 200,
            Languages =
            [
                new("ru", 0.795),
                new("uk", 0.2),
                new("mt", 0.005),
            ],
        });
        var noise = Chat("noise", messages: 50, owner: new ChatSummarySide
        {
            TextMessagesCount = 8,
            Languages = [new("mt", 1)],
        });

        // Act
        var view = View(1, mixed, noise);

        // Assert
        view.LanguageMap.Should().ContainSingle().Which.Name.Should().Be("mixed");
        view.LanguageMap[0].Languages.Select(share => share.Language).Should().Equal("ru", "uk");
        view.GlobalLanguageSplit.Select(slice => slice.Language).Should().Equal("ru", "uk", DetectedLanguageRows.OtherName);
        // ru = 0.795*200 = 159, uk = 40, mt = 1 + 8; the shares stay over the whole total.
        view.GlobalLanguageSplit[0].Share.Should().BeApproximately(100.0 * 159 / 208, 1e-9);
        view.GlobalLanguageSplit[2].Share.Should().BeApproximately(100.0 * 9 / 208, 1e-9);
    }

    [Fact]
    public void Leagues_SkipNonHumanChats_WhileTheOtherSectionsKeepThem()
    {
        // Arrange — the bot out-scores the friend on every league metric, so only the filter can keep it off the top.
        var friend = Chat("friend", messages: 50, balance: 0.8, initiative: 60,
            ownerGap: TimeSpan.FromMinutes(5), othersGap: TimeSpan.FromMinutes(4), styleSimilarity: 0.7, monthly: [(2024, 1, 50)]);
        var bot = Chat("bot", messages: 90, balance: 0.95, initiative: 70,
            ownerGap: TimeSpan.FromSeconds(1), othersGap: TimeSpan.FromSeconds(1), styleSimilarity: 0.9, monthly: [(2024, 1, 90)]);
        var result = new GlobalAnalysisResult([friend, bot], Floors(1));
        var nonHuman = new HashSet<string> { GlobalPresentationContext.ChatKey(DialogKind.Private, IdOf("bot")) };

        // Act
        var view = new GlobalRelationshipsView(result, DialogKind.Private, nonHuman);
        var presentation = new GlobalPresentationContext(result);

        // Assert
        view.HasNonHumanChats.Should().BeTrue();

        ChatLeague[] leagues = [.. view.BalanceLeagues, .. view.InitiativeLeagues, view.StyleMirroringLeague];
        foreach (var league in leagues)
        {
            presentation.BuildChatBreakdown(league.Key, league.Metric, league.Columns, topK: 10)
                .NamedRows.Select(row => row.Name).Should().Equal(["friend"], league.Title);
        }

        view.IAnswerFastest.Select(entry => entry.Name).Should().Equal("friend");
        view.TheyAnswerFastest.Select(entry => entry.Name).Should().Equal("friend");

        view.ChatsOfTheYear.Single().WinnerName.Should().Be("bot");
        view.RecencySlices.Sum(slice => slice.Count).Should().Be(2);
    }

    [Fact]
    public void StyleMirroring_IsHidden_WhenOnlyNonHumanChatsCarryASimilarity()
    {
        // Arrange
        var bot = Chat("bot", messages: 50, styleSimilarity: 0.9);
        var friend = Chat("friend", messages: 50, styleSimilarity: null);
        var result = new GlobalAnalysisResult([bot, friend], Floors(1));
        var nonHuman = new HashSet<string> { GlobalPresentationContext.ChatKey(DialogKind.Private, IdOf("bot")) };

        // Act & Assert
        new GlobalRelationshipsView(result, DialogKind.Private, nonHuman).HasStyleMirroring.Should().BeFalse();
        new GlobalRelationshipsView(result, DialogKind.Private).HasStyleMirroring.Should().BeTrue();
    }

    [Fact]
    public void RhythmLeague_RanksChatsOfAThousandMessagesWithABurstiness_AndSplitsFewerThanTenInHalves()
    {
        // Arrange
        var view = View(1,
            Chat("even", messages: 1_000, burstiness: 0.3),
            Chat("bursty", messages: 1_500, burstiness: 0.7),
            Chat("middle", messages: 2_000, burstiness: 0.5),
            Chat("short", messages: 999, burstiness: 0.1),
            Chat("unrated", messages: 3_000));

        // Assert
        view.RhythmLeagueFloor.Should().Be(GlobalRelationshipsView.RhythmLeagueMinMessages);
        view.HasRhythmLeague.Should().BeTrue();
        view.SteadiestChats.Select(row => (row.Rank, row.Name)).Should().Equal((1, "even"), (2, "middle"));
        view.BurstiestChats.Should().ContainSingle().Which.Should().Be(
            new RhythmLeagueRow(1, GlobalPresentationContext.ChatKey(DialogKind.Private, IdOf("bursty")), "bursty", 0.7, 1_500));
    }

    [Fact]
    public void RhythmLeague_ShowsFiveAtEachEnd_WhenThereAreTenChatsOrMore()
    {
        // Arrange
        var view = View(1, [.. Enumerable.Range(0, 12).Select(index => Chat($"c{index:00}", messages: 1_000, burstiness: index / 10.0))]);

        // Assert
        view.SteadiestChats.Select(row => row.Name).Should().Equal("c00", "c01", "c02", "c03", "c04");
        view.BurstiestChats.Select(row => row.Name).Should().Equal("c11", "c10", "c09", "c08", "c07");
        view.BurstiestChats.Select(row => row.Rank).Should().Equal(1, 2, 3, 4, 5);
    }

    [Fact]
    public void RhythmLeague_NeedsTwoChats_AndSkipsNonHumanOnes()
    {
        // Arrange
        var result = new GlobalAnalysisResult(
            [Chat("friend", messages: 1_000, burstiness: 0.4), Chat("bot", messages: 1_000, burstiness: 0.9)], Floors(1));
        var nonHuman = new HashSet<string> { GlobalPresentationContext.ChatKey(DialogKind.Private, IdOf("bot")) };

        // Act
        var withoutTheBot = new GlobalRelationshipsView(result, DialogKind.Private, nonHuman);
        var withTheBot = new GlobalRelationshipsView(result, DialogKind.Private);

        // Assert
        withoutTheBot.HasRhythmLeague.Should().BeFalse();
        withoutTheBot.SteadiestChats.Should().BeEmpty();
        withTheBot.SteadiestChats.Select(row => row.Name).Should().Equal("friend");
        withTheBot.BurstiestChats.Select(row => row.Name).Should().Equal("bot");
    }

    [Fact]
    public void RhythmLeagueFloor_FollowsAHigherLeagueFloor()
    {
        // Arrange
        var view = View(2_000,
            Chat("big", messages: 2_500, burstiness: 0.3),
            Chat("bigger", messages: 3_000, burstiness: 0.6),
            Chat("mid", messages: 1_500, burstiness: 0.9));

        // Assert
        view.RhythmLeagueFloor.Should().Be(2_000);
        view.SteadiestChats.Concat(view.BurstiestChats).Select(row => row.Name).Should().BeEquivalentTo("big", "bigger");
    }

    private static ChatSummary Words(
        string id, double? mine, int myWords, double? theirs = null, int theirWords = 0, DialogKind kind = DialogKind.Private) =>
        Chat(id, messages: 100, kind: kind) with
        {
            Owner = new ChatSummarySide { WordsCount = myWords },
            Others = new ChatSummarySide { WordsCount = theirWords },
            OwnerVocabularyRichness = mine,
            OthersVocabularyRichness = theirs,
        };

    [Fact]
    public void VocabularyRichness_RanksEachSideFromFiveThousandWordsOfItsOwn()
    {
        // Arrange
        var view = View(1,
            Words("both", mine: 0.60, myWords: 5_000, theirs: 0.65, theirWords: 6_000),
            Words("shortMine", mine: 0.70, myWords: 4_999, theirs: 0.62, theirWords: 5_000),
            Words("shortTheirs", mine: 0.55, myWords: 8_000, theirs: 0.70, theirWords: 4_999),
            Words("noValue", mine: null, myWords: 9_000));

        // Assert
        GlobalRelationshipsView.VocabularyMinWords.Should().Be(5_000);
        view.HasVocabularyRichness.Should().BeTrue();
        view.MyRichestVocabulary.Select(row => (row.Rank, row.Name, row.Richness, row.WordsCount))
            .Should().Equal((1, "both", 0.60, 5_000), (2, "shortTheirs", 0.55, 8_000));
        view.PartnersRichestVocabulary.Select(row => (row.Rank, row.Name, row.Richness, row.WordsCount))
            .Should().Equal((1, "both", 0.65, 6_000), (2, "shortMine", 0.62, 5_000));
    }

    [Fact]
    public void VocabularyRichness_IsAbsent_WhenNoSideReachesFiveThousandWords()
    {
        // Arrange
        var view = View(1, Words("small", mine: 0.69, myWords: 1_000, theirs: 0.70, theirWords: 900));

        // Assert
        view.HasVocabularyRichness.Should().BeFalse();
    }

    [Fact]
    public void VocabularyRichness_ShowsMyFiveRichestAndFivePlainest_KeepingTheirRanks()
    {
        // Arrange
        var view = View(1, [.. Enumerable.Range(0, 12).Select(index => Words($"c{index:00}", mine: index / 100.0, myWords: 5_000))]);

        // Assert
        view.MyRichestVocabulary.Select(row => (row.Rank, row.Name)).Should().Equal(
            (1, "c11"), (2, "c10"), (3, "c09"), (4, "c08"), (5, "c07"),
            (8, "c04"), (9, "c03"), (10, "c02"), (11, "c01"), (12, "c00"));
        view.PartnersRichestVocabulary.Should().BeEmpty();
    }

    [Fact]
    public void VocabularyRichness_HasNoPartnersInGroups_AndSkipsNonHumanChats()
    {
        // Arrange
        var groups = new GlobalAnalysisResult(
            [Words("group", mine: 0.6, myWords: 5_000, theirs: 0.7, theirWords: 50_000, kind: DialogKind.Group)], Floors(1));
        var privates = new GlobalAnalysisResult(
            [Words("friend", mine: 0.6, myWords: 5_000), Words("bot", mine: 0.9, myWords: 5_000)], Floors(1));
        var nonHuman = new HashSet<string> { GlobalPresentationContext.ChatKey(DialogKind.Private, IdOf("bot")) };

        // Act
        var groupView = new GlobalRelationshipsView(groups, DialogKind.Group);
        var privateView = new GlobalRelationshipsView(privates, DialogKind.Private, nonHuman);

        // Assert
        groupView.MyRichestVocabulary.Select(row => row.Name).Should().Equal("group");
        groupView.PartnersRichestVocabulary.Should().BeEmpty();
        privateView.MyRichestVocabulary.Select(row => row.Name).Should().Equal("friend");
    }

    [Fact]
    public void CircleLayers_NameEachLayerAfterItsSize_WithItsRanks()
    {
        // Arrange
        var lastDay = new DateTime(2024, 6, 1);
        var chats = Enumerable.Range(1, 20).Select(index => Chat($"p{index:00}", messages: 100 - index, last: lastDay)).ToArray();

        // Act
        var layers = View(1, chats).CircleLayers;

        // Assert
        layers.Select(layer => layer.Title).Should().Equal(
            "Closest 5 — ranks 1–5", "Close 15 — ranks 6–15", "Friends 50 — ranks 16–50", "Acquaintances 150 — ranks 51–150");
        layers.Select(layer => layer.People.Count).Should().Equal(5, 10, 5, 0);
    }
}
