using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global.Tabs;

public class GlobalAggregatesTabTests
{
    private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [Fact]
    public void TopWords_FollowTheCardsMinLengthField()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GlobalAggregatesTextTabComponent());
        Drive(tab, ResultWithWords(new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["кіт"] = 9,
            ["собака"] = 5,
            ["яблуко"] = 3,
        }));
        var defaultTop = TopWords(tab);

        // Act
        GetMember<WordCloudSettings>(tab, "CloudSettings").MinWordLength = 6;
        var longerTop = TopWords(tab);

        // Assert
        defaultTop.Should().Equal("кіт", "собака", "яблуко");
        longerTop.Should().Equal("собака", "яблуко");
    }

    [Fact]
    public void ScopeRowRatio_DividesTheFirstScopeByTheSecond()
    {
        // Arrange
        var row = ScopeStatRow.Count("Messages", scope => scope.MessagesCount);
        using var _ = CultureScope.Invariant();

        // Act
        var ratio = row.Ratio(new GlobalScope { MessagesCount = 10 }, new GlobalScope { MessagesCount = 4 });

        // Assert
        ratio.Should().Be("2.50×");
    }

    [Fact]
    public void ScopeRowRatio_NothingOnEitherSide_IsNotComparable()
    {
        // Arrange
        var row = ScopeStatRow.Count("Declined", scope => scope.DeclinedCallsCount);

        // Act & Assert
        row.Ratio(new GlobalScope(), new GlobalScope()).Should().Be("—");
    }

    [Fact]
    public void ScopeRowRatio_OneAgainstAThousand_ReadsUnderAHundredth()
    {
        // Arrange
        using var _ = CultureScope.Invariant();
        var row = ScopeStatRow.Count("Messages", totals => totals.MessagesCount);

        // Act & Assert
        row.Ratio(new GlobalScope { MessagesCount = 1 }, new GlobalScope { MessagesCount = 1000 }).Should().Be("<0.01×");
    }

    [Fact]
    public void ScopeRowRatio_RowWithoutMagnitude_IsNotComparable()
    {
        // Arrange
        var row = new ScopeStatRow("Peak hour", _ => "23:00");

        // Act & Assert
        row.Ratio(new GlobalScope { MessagesCount = 10 }, new GlobalScope { MessagesCount = 4 }).Should().Be("—");
    }

    [Fact]
    public void MediaTable_ListsLinksLast_BelowTheTotalsThatLeaveThemOut()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GlobalAggregatesMediaTabComponent());
        Drive(tab, ResultWithMedia(new ChatSummarySide
        {
            MessagesCount = 20,
            MediaCounts = MediaCounts.Of((MediaType.Photo, 4), (MediaType.File, 2)),
            LinksCount = 9,
        }));

        // Act
        var names = MediaRowNames(tab);

        // Assert
        names.Should().Equal("Photos", "Files", "Total media files", "Total media size", MediaTypeLabels.LinksNotCountedAsMedia);
    }

    [Theory]
    [InlineData(typeof(GlobalAggregatesTextTabComponent), false)]
    [InlineData(typeof(GlobalAggregatesTimeTabComponent), false)]
    [InlineData(typeof(GlobalAggregatesCountsTabComponent), true)]
    [InlineData(typeof(GlobalAggregatesMediaTabComponent), true)]
    public void TheIntroOfGroups_TellsOfTheAverageOtherMember_OnlyBesideATableThatHasOne(Type tabType, bool tells)
    {
        // Arrange
        var tab = (GlobalTabBase)Activator.CreateInstance(tabType)!;
        typeof(GlobalTabBase).GetProperty(nameof(GlobalTabBase.Scope))!.SetValue(tab, DialogKind.Group);

        // Act
        var intro = GetMember<string>(tab, "ScopeIntro");

        // Assert
        intro.Contains("Average other member", StringComparison.Ordinal).Should().Be(tells);
        intro.Should().Contain("Me = my messages across all groups").And.Contain("Other members = every other member merged");
    }

    [Fact]
    public async Task WhatIPassOn_FromTwoPeopleOfOneName_ShowsARowForEach()
    {
        // Arrange
        var chat = ChatOf2024() with
        {
            OwnerForwardSources =
            [
                new ChatSummaryForwardSource { Name = "Anna", SourceUserId = "11", Count = 1 },
                new ChatSummaryForwardSource { Name = "Anna", SourceUserId = "12", Count = 1 },
            ],
        };
        await using var host = new TabRenderHost(new ScopedAppState());
        await host.Summaries.Upsert(chat, new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc), TestContext.Current.CancellationToken);

        // Act
        var markup = await host.RenderAsync(
            typeof(GlobalAggregatesMediaTab),
            new Dictionary<string, object> { [nameof(GlobalTabBase.Result)] = new GlobalAnalysisResult([chat]) },
            []);

        // Assert
        Regex.Count(markup, @">\s*Anna\s*<").Should().Be(2);
    }

    [Fact]
    public void MediaTable_WithoutLinks_EndsOnTheTotals()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GlobalAggregatesMediaTabComponent());
        Drive(tab, ResultWithMedia(new ChatSummarySide { MessagesCount = 20, MediaCounts = MediaCounts.Of((MediaType.Photo, 4)) }));

        // Act
        var names = MediaRowNames(tab);

        // Assert
        names.Should().Equal("Photos", "Total media files", "Total media size");
    }

    [Fact]
    public void VoiceAndVideoTable_HasNoRowForATypeTheSourceNeverHas()
    {
        // Arrange
        var chat = ChatOf2024() with { All = new ChatSummarySide { MessagesCount = 20, MediaCounts = MediaCounts.Of((MediaType.VoiceMsg, 3)) } };
        var tab = TestCircuit.Inject(new GlobalAggregatesMediaTabComponent());
        Drive(tab, new GlobalAnalysisResult([chat], mediaTypes: MediaTypeSet.Of([MediaType.VoiceMsg, MediaType.SharedReel])));

        // Act
        var names = GetMember<IReadOnlyList<ScopeStatRow>>(tab, "VoiceAndVideoRows").Select(row => row.Name);

        // Assert
        names.Should().Equal("Voice messages", "Voice/video duration");
    }

    [Theory]
    [InlineData(true, "Voice & video")]
    [InlineData(false, "Voice messages")]
    public void TheGroupsRecordingsCard_NamesWhatTheSourceHas(bool hasVideoMessages, string expected)
    {
        // Arrange
        MediaType[] types = hasVideoMessages ? [MediaType.VoiceMsg, MediaType.VideoMsg] : [MediaType.VoiceMsg];
        var tab = TestCircuit.Inject(new GroupsMediaTab());
        Drive(tab, new GlobalAnalysisResult([ChatOf2024()], mediaTypes: MediaTypeSet.Of(types)));

        // Act
        var title = GetMember<string>(tab, "CallsAndVoiceTitle");

        // Assert
        title.Should().Be(expected);
    }

    [Fact]
    public void ASourceWithoutFileDetails_HasNoSizeOrDurationRow()
    {
        // Arrange
        var chat = ChatOf2024() with { All = new ChatSummarySide { MessagesCount = 20, MediaCounts = MediaCounts.Of((MediaType.Photo, 1), (MediaType.VoiceMsg, 3)) } };
        var tab = TestCircuit.Inject(new GlobalAggregatesMediaTabComponent());
        Drive(tab, new GlobalAnalysisResult([chat], knownData: SourceData.All & ~SourceData.MediaDetails));

        // Act
        var media = MediaRowNames(tab);
        var voice = GetMember<IReadOnlyList<ScopeStatRow>>(tab, "VoiceAndVideoRows").Select(row => row.Name);

        // Assert
        media.Should().NotContain("Total media size");
        voice.Should().NotContain("Voice/video duration");
    }

    [Fact]
    public void MediaTable_NamesTheShares_ThatASummaryCounts()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GlobalAggregatesMediaTabComponent());
        Drive(tab, ResultWithMedia(new ChatSummarySide { MessagesCount = 20, MediaCounts = MediaCounts.Of((MediaType.SharedReel, 5), (MediaType.SharedStory, 1)) }));

        // Act
        var names = MediaRowNames(tab);

        // Assert
        names.Should().Equal("Shared reels", "Stories", "Total media files", "Total media size");
    }

    [Fact]
    public void CallTime_OfASideWhoseAnsweredCallsKeptNoLength_IsADash_AndHasNoRatio()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GlobalAggregatesMediaTabComponent());
        Drive(tab, Summaries.Result(ChatOf2024() with
        {
            Owner = new ChatSummarySide
            {
                MessagesCount = 10,
                AudioCallsCount = 2,
                CompletedCallsCount = 2,
                TimedCallsCount = 2,
                AudioCallsDurationSeconds = 600,
            },
            Others = new ChatSummarySide { MessagesCount = 10, AudioCallsCount = 1, CompletedCallsCount = 1 },
            All = new ChatSummarySide
            {
                MessagesCount = 20,
                AudioCallsCount = 3,
                CompletedCallsCount = 3,
                TimedCallsCount = 2,
                AudioCallsDurationSeconds = 600,
            },
        }));

        // Act
        var callTime = CallTimeRow(tab);

        // Assert
        callTime.Cells.Should().Equal("10m", "—", "—", "10m");
    }

    [Fact]
    public void CallTime_OfSidesThatKeptTheirLengths_ReadsTheSumsAndTheirRatio()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GlobalAggregatesMediaTabComponent());
        using var _ = CultureScope.Invariant();
        Drive(tab, Summaries.Result(ChatOf2024() with
        {
            Owner = new ChatSummarySide
            {
                MessagesCount = 10,
                AudioCallsCount = 1,
                CompletedCallsCount = 1,
                TimedCallsCount = 1,
                AudioCallsDurationSeconds = 600,
            },
            Others = new ChatSummarySide
            {
                MessagesCount = 10,
                AudioCallsCount = 1,
                CompletedCallsCount = 1,
                TimedCallsCount = 1,
                AudioCallsDurationSeconds = 300,
            },
            All = new ChatSummarySide
            {
                MessagesCount = 20,
                AudioCallsCount = 2,
                CompletedCallsCount = 2,
                TimedCallsCount = 2,
                AudioCallsDurationSeconds = 900,
            },
        }));

        // Act
        var callTime = CallTimeRow(tab);

        // Assert
        callTime.Cells.Should().Equal("10m", "5m", "2.00×", "15m");
    }

    [Theory]
    [InlineData(0, "—")]
    [InlineData(1, "10m")]
    public void OverviewCallTime_IsADash_WhereNoAnsweredCallKeptItsLength(int timedCalls, string expected)
    {
        // Arrange
        var tab = TestCircuit.Inject(new GlobalOverviewTabComponent());
        Drive(tab, Summaries.Result(ChatOf2024() with
        {
            All = new ChatSummarySide
            {
                MessagesCount = 20,
                AudioCallsCount = 2,
                CompletedCallsCount = 1,
                TimedCallsCount = timedCalls,
                AudioCallsDurationSeconds = timedCalls * 600,
            },
        }));

        // Act
        var callTime = GetMember<IEnumerable>(tab, "Kpis").Cast<object>()
            .Single(kpi => GetMember<string>(kpi, "Title") == "Call time");

        // Assert
        GetMember<string>(callTime, "Value").Should().Be(expected);
    }

    [Fact]
    public void MessageLengths_OfASideWithoutText_AreADash_AndHaveNoRatio()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GlobalAggregatesCountsTabComponent());
        using var _ = CultureScope.Invariant();
        var ownText = new ChatSummarySide
        {
            MessagesCount = 2,
            TextMessagesCount = 2,
            CharsCount = 30,
            MessageLengthHistogram = new Dictionary<int, int> { [10] = 1, [20] = 1 },
        };
        Drive(tab, Summaries.Result(ChatOf2024() with
        {
            Owner = ownText,
            Others = new ChatSummarySide { MessagesCount = 3, MediaCounts = MediaCounts.Of((MediaType.Photo, 3)) },
            All = ownText with { MessagesCount = 5, MediaCounts = MediaCounts.Of((MediaType.Photo, 3)) },
        }));

        // Act
        var rows = GetMember<ComparisonTableModel>(tab, "CountsTable").Rows;
        var average = rows.Single(row => row.Name == "Average message length");
        var median = rows.Single(row => row.Name == "Median message length");

        // Assert
        average.Cells.Should().Equal("15.00", "—", "—", "15.00");
        median.Cells.Should().Equal("15", "—", "—", "15");
    }

    [Fact]
    public void CountsTable_ExplainsLines()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GlobalAggregatesCountsTabComponent());
        Drive(tab, Summaries.Result(ChatOf2024()));

        // Act
        var rows = GetMember<ComparisonTableModel>(tab, "CountsTable").Rows;

        // Assert
        rows.Single(row => row.Name == "Lines").Tooltip.Should().Be(MetricHelp.Hint(MetricKey.Lines));
    }

    [Fact]
    public void GroupCounts_SetMeAgainstTheAverageOtherMember_AsTheOverviewDoes_AndAgainstAllTheOthers()
    {
        // Arrange — four others wrote 120 beside my 30, two others 40 beside my 10: 30 and 20 per other member.
        var tab = TestCircuit.Inject(new GroupsCountsTab());
        using var _ = CultureScope.Invariant();
        var result = Summaries.Result(
            GroupOf(5, Side(messages: 30, words: 300), Side(messages: 120, words: 600)),
            GroupOf(3, Side(messages: 10, words: 100), Side(messages: 40, words: 400)));
        Drive(tab, result);

        // Act
        var rows = GetMember<ComparisonTableModel>(tab, "CountsTable").Rows;
        var overview = new GlobalMeVsPartnersView(result, DialogKind.Group, new StatisticsConfiguration()).Rows
            .Single(row => row.Key == "messages");

        // Assert
        var messages = rows.Single(row => row.Name == "Messages");
        messages.Cells.Take(GroupComparedCells).Should().Equal("40", "50.00", "0.80×", "160", "0.25×");
        messages.Cells[AverageMemberRatio].Should().Be(overview.Ratio);
        rows.Single(row => row.Name == "Words").Cells.Take(GroupComparedCells).Should().Equal("400", "350.00", "1.14×", "1,000", "0.40×");
    }

    [Fact]
    public void GroupCounts_NameTheAverageOtherMember_BetweenMeAndTheOtherMembers_EachWithItsRatio()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GroupsCountsTab());
        Drive(tab, Summaries.Result(GroupOf(5, Side(messages: 30, words: 300), Side(messages: 120, words: 600))));

        // Act
        var columns = GetMember<ComparisonTableModel>(tab, "CountsTable").Columns;

        // Assert
        columns.Select(column => column.Title).Should().Equal(
            GlobalScopeNames.Me, "Average other member", ParticipantRatio.ColumnTitle,
            GlobalScopeNames.Others(DialogKind.Group), ParticipantRatio.ColumnTitle, GlobalScopeNames.All);
        columns.Where(column => column.Kind == ComparisonColumnKind.Ratio).Should().AllSatisfy(column => column.Hint.Should().NotBeNullOrEmpty());
    }

    [Fact]
    public void GroupCounts_SetTheLengthsAndDistinctWordsAgainstTheOtherMembersAlone()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GroupsCountsTab());
        using var _ = CultureScope.Invariant();
        Drive(tab, Summaries.Result(GroupOf(5,
            Side(messages: 30, words: 300) with { TextMessagesCount = 30, CharsCount = 600, WordCounts = Words("a", "b") },
            Side(messages: 120, words: 600) with { TextMessagesCount = 120, CharsCount = 1200, WordCounts = Words("a", "b", "c", "d") })));

        // Act
        var rows = GetMember<ComparisonTableModel>(tab, "CountsTable").Rows;

        // Assert
        rows.Single(row => row.Name == "Average message length").Cells.Take(GroupComparedCells).Should().Equal("20.00", "—", "—", "10.00", "2.00×");
        rows.Single(row => row.Name == "Distinct words").Cells.Take(GroupComparedCells).Should().Equal("2", "—", "—", "4", "0.50×");
    }

    [Fact]
    public void GroupMedia_SetMeAgainstTheAverageOtherMember()
    {
        // Arrange — 4 photos of mine against 12 of three others.
        var tab = TestCircuit.Inject(new GroupsMediaTab());
        using var _ = CultureScope.Invariant();
        var photos = (int count) => MediaCounts.Of((MediaType.Photo, count));
        Drive(tab, Summaries.Result(GroupOf(4,
            Side(messages: 20, words: 0) with { MediaCounts = photos(4) },
            Side(messages: 60, words: 0) with { MediaCounts = photos(12) }) with
        {
            All = new ChatSummarySide { MessagesCount = 80, MediaCounts = photos(16) },
        }));

        // Act
        var rows = GetMember<ComparisonTableModel>(tab, "MediaTable").Rows;

        // Assert
        rows.Single(row => row.Name == "Photos").Cells.Take(GroupComparedCells).Should().Equal("4", "4.00", "1.00×", "12", "0.33×");
    }

    [Fact]
    public void GroupTime_LeavesTheRowOfAllOut_AndDoesNotDefineIt()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GroupsTimeTab());

        // Act
        Drive(tab, Summaries.Result(GroupOf(5, Side(messages: 30, words: 0), Side(messages: 120, words: 0))));

        // Assert
        SeriesNames(tab, "HourSeries").Should().Equal(GlobalScopeNames.Me, GlobalScopeNames.Others(DialogKind.Group));
        SeriesNames(tab, "WeekdaySeries").Should().Equal(GlobalScopeNames.Me, GlobalScopeNames.Others(DialogKind.Group));
        GetMember<string>(tab, "ScopeIntro").Should().NotContain("All =");
    }

    [Fact]
    public void PrivateTime_KeepsTheRowOfAll()
    {
        // Arrange
        var tab = TestCircuit.Inject(new GlobalAggregatesTimeTabComponent());

        // Act
        Drive(tab, Summaries.Result(ChatOf2024()));

        // Assert
        SeriesNames(tab, "HourSeries").Should().Equal(GlobalScopeNames.Me, GlobalScopeNames.Others(DialogKind.Private), GlobalScopeNames.All);
        GetMember<string>(tab, "ScopeIntro").Should().Contain("All =");
    }

    // Me, the average other member and its "×", the other members and theirs, before All.
    private const int GroupComparedCells = 5;
    private const int AverageMemberRatio = 2;

    private static ChatSummary GroupOf(int members, ChatSummarySide owner, ChatSummarySide others) =>
        Summaries.Chat($"group-{members}-{owner.MessagesCount}", owner.MessagesCount + others.MessagesCount, DialogKind.Group) with
        {
            ParticipantsCount = members,
            Owner = owner,
            Others = others,
        };

    private static ChatSummarySide Side(int messages, int words) =>
        new() { MessagesCount = messages, WordsCount = words };

    private static Dictionary<string, int> Words(params string[] words) =>
        words.ToDictionary(word => word, _ => 1, StringComparer.Ordinal);

    private sealed class GroupsCountsTab : GlobalAggregatesCountsTabComponent
    {
        public GroupsCountsTab() => Scope = DialogKind.Group;
    }

    private sealed class GroupsTimeTab : GlobalAggregatesTimeTabComponent
    {
        public GroupsTimeTab() => Scope = DialogKind.Group;
    }

    private static IEnumerable<string> SeriesNames(GlobalAggregatesTimeTabComponent tab, string member) =>
        GetMember<IReadOnlyList<ScopeSeries>>(tab, member).Select(series => series.Name);

    private static ComparisonRow CallTimeRow(GlobalAggregatesMediaTabComponent tab) =>
        GetMember<ComparisonTableModel>(tab, "CallsAndVoiceTable").Rows.Single(row => row.Name == "Call time");

    private sealed class GroupsMediaTab : GlobalAggregatesMediaTabComponent
    {
        public GroupsMediaTab() => Scope = DialogKind.Group;
    }

    private static IReadOnlyList<string> MediaRowNames(GlobalAggregatesMediaTabComponent tab) =>
        [.. GetMember<IReadOnlyList<ScopeStatRow>>(tab, "MediaRows").Select(row => row.Name)];

    private static GlobalAnalysisResult ResultWithMedia(ChatSummarySide all) =>
        Summaries.Result(ChatOf2024() with { All = all });

    private static GlobalAnalysisResult ResultWithWords(Dictionary<string, int> wordCounts) =>
        Summaries.Result(ChatOf2024() with { All = new ChatSummarySide { MessagesCount = 20, WordCounts = wordCounts } });

    private static ChatSummary ChatOf2024() => Summaries.Chat("1", first: new DateTime(2024, 1, 1));

    private static IReadOnlyList<string> TopWords(GlobalAggregatesTextTabComponent tab) =>
        GetMember<IReadOnlyList<AggregateTokenCount>>(tab, "TopWords").Select(word => word.Token).ToList();

    private static void Drive(GlobalTabBase tab, GlobalAnalysisResult result)
    {
        typeof(GlobalTabBase).GetProperty(nameof(GlobalTabBase.Result))!.SetValue(tab, result);
        typeof(ComponentBase).GetMethod("OnParametersSet", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(tab, null);
    }

    private static T GetMember<T>(object tab, string name) =>
        (T)tab.GetType().GetProperty(name, MemberFlags)!.GetGetMethod(nonPublic: true)!.Invoke(tab, null)!;
}
