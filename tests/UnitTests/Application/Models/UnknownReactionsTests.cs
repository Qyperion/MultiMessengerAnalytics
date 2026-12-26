using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class UnknownReactionsTests
{
    private static readonly ProviderData AllButReactions = ProviderSets.AllData & ~ProviderData.Reactions;
    private static readonly ProviderData AllButRepliesAndReactions = AllButReactions & ~ProviderData.ReplyLinks;
    private static readonly SourceData NoReactions = SourceData.All & ~SourceData.Reactions;

    public static TheoryData<string> Conversations => ["private", "group"];

    private static DialogAnalysisResult Conversation(string kind) => kind == "group" ? Analyses.Group(6) : Analyses.Private();

    private static IEnumerable<string> VisibleTabKeys(DialogAnalysisResult statistics)
    {
        static IEnumerable<StatTabDefinition> Flatten(IEnumerable<StatTabDefinition> tabs) =>
            tabs.SelectMany(tab => Flatten(tab.Children).Prepend(tab));

        return Flatten(DialogStatTabs.VisibleFor(statistics, ownerUserId: null, showDebug: false)).Select(tab => tab.Key);
    }

    [Theory]
    [MemberData(nameof(Conversations))]
    public void WithoutReactions_NoScopeCountsThem(string kind)
    {
        // Act
        var statistics = Conversation(kind).ToldOnly(AllButReactions);

        // Assert
        statistics.UsersStatistics.Should().OnlyContain(scope => scope.ReactionStatistics == null);
    }

    [Theory]
    [MemberData(nameof(Conversations))]
    public void WithEverythingTold_ReactionsAreCountedAsBefore(string kind)
    {
        // Arrange
        var statistics = Conversation(kind);

        // Act
        var told = statistics.ToldOnly(ProviderSets.AllData);

        // Assert
        told.UsersStatistics.Select(scope => scope.Reactions.TotalReactions)
            .Should().Equal(statistics.UsersStatistics.Select(scope => scope.Reactions.TotalReactions));
    }

    [Fact]
    public void TheReactionsTab_IsOfferedOnlyWhenTheSourceHasReactions()
    {
        // Arrange
        var statistics = Analyses.Private();

        // Act & Assert
        VisibleTabKeys(statistics).Should().Contain(DialogStatTabKeys.ReactionStatsTabKey);
        VisibleTabKeys(statistics.ToldOnly(AllButReactions)).Should().NotContain(DialogStatTabKeys.ReactionStatsTabKey);
    }

    [Fact]
    public void TheInfluenceTab_StaysWhileTheSourceTellsRepliesOrReactions()
    {
        // Arrange
        var statistics = Analyses.Group(6);

        // Act & Assert
        VisibleTabKeys(statistics.ToldOnly(AllButReactions)).Should().Contain(DialogStatTabKeys.InfluenceTabKey);
        VisibleTabKeys(statistics.ToldOnly(ProviderSets.AllData & ~ProviderData.ReplyLinks)).Should().Contain(DialogStatTabKeys.InfluenceTabKey);
        VisibleTabKeys(statistics.ToldOnly(AllButRepliesAndReactions)).Should().NotContain(DialogStatTabKeys.InfluenceTabKey);
    }

    [Fact]
    public void AMemberWithoutReactions_HasNoReactionsReceived()
    {
        // Arrange
        var member = Analyses.Private().ToldOnly(AllButReactions).UsersStatistics[1];

        // Act & Assert
        PairStatRows.ReactionsReceived.Magnitude!(member).Should().BeNull();
    }

    [Fact]
    public void TheOverview_NamesReactions_WhoseTabIsNotOffered()
    {
        // Act & Assert
        new OverviewProbe(Analyses.Private().ToldOnly(AllButReactions)).Note.Should().Be(ProviderSets.NoteFor(ProviderData.Reactions));
    }

    [Fact]
    public void StyleTrends_OfferNoReactionMetric_AndSayWhy()
    {
        // Act
        var told = new StyleTrendsProbe(Analyses.Private().ToldOnly(ProviderSets.AllData));
        var untold = new StyleTrendsProbe(Analyses.Private().ToldOnly(AllButReactions));

        // Assert
        told.Metrics.Should().Contain(TrendMetric.ReactionCoveragePercent);
        told.Note.Should().BeNull();
        untold.Metrics.Should().NotContain([TrendMetric.MeanReactionsPerMessage, TrendMetric.ReactionCoveragePercent])
            .And.HaveCount(told.Metrics.Count - 2);
        untold.Note.Should().Be(ProviderSets.NoteFor(ProviderData.Reactions));
    }

    [Fact]
    public void Global_DropsWhatStandsOnReactions()
    {
        // Arrange
        ChatSummary[] chats = [Summaries.Chat("chat", 100)];

        // Act
        var told = new GlobalMeVsPartnersView(new GlobalAnalysisResult(chats), DialogKind.Private, new StatisticsConfiguration());
        var left = new GlobalMeVsPartnersView(
            new GlobalAnalysisResult(chats, knownData: NoReactions), DialogKind.Private, new StatisticsConfiguration());

        // Assert
        told.Rows.Select(row => row.Key).Should().Contain("reactions");
        left.Rows.Select(row => row.Key).Should().NotContain("reactions").And.HaveCount(told.Rows.Count - 1);
        GlobalChatsView.RankMetricsFor(isGroup: false, NoReactions).Select(metric => metric.Key).Should().NotContain("reactions");
        ChatTableColumns.OfferedIn(isGroup: false, NoReactions).Select(column => column.Key).Should().NotContain(ChatTableColumns.Reactions);
        ChatTableColumns.OfferedIn(isGroup: false).Select(column => column.Key).Should().Contain(ChatTableColumns.Reactions);
    }

    [Fact]
    public void GlobalTabs_SayOnceThatReactionsAreLeftOut()
    {
        // Arrange
        var result = new GlobalAnalysisResult([], knownData: NoReactions);
        var note = ProviderSets.NoteFor(ProviderData.Reactions);

        // Act & Assert
        new GlobalTextProbe(result).Note.Should().Be(note);
        new GlobalRecordsProbe(result).Note.Should().Be(note);
        new GlobalRecordsProbe(result).Titles.Should().NotContain("Most reacted message");
        new GlobalRecordsProbe(new GlobalAnalysisResult([])).Titles.Should().Contain("Most reacted message");
        new GlobalTextProbe(new GlobalAnalysisResult([])).Note.Should().BeNull();
    }

    private sealed class OverviewProbe : CountStatisticsTabComponent
    {
        public OverviewProbe(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            AppState = ProviderAppState.Telling(ProviderData.None);
        }

        public string? Note => LeftOutNote;
    }

    private sealed class StyleTrendsProbe : StyleTrendsTabComponent
    {
        public StyleTrendsProbe(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            AppState = ProviderAppState.Telling(ProviderData.None);
        }

        public IReadOnlyList<TrendMetric> Metrics => ShownMetrics;

        public string? Note => ReactionsNote;
    }

    private sealed class GlobalTextProbe : GlobalAggregatesTextTabComponent
    {
        public GlobalTextProbe(GlobalAnalysisResult result)
        {
            AppState = ProviderAppState.Telling(ProviderData.None);
            Result = result;
        }

        public string? Note => ReactionsNote;
    }

    private sealed class GlobalRecordsProbe : GlobalRecordsTabComponent
    {
        public GlobalRecordsProbe(GlobalAnalysisResult result)
        {
            AppState = ProviderAppState.Telling(ProviderData.None);
            Result = result;
        }

        public string? Note => LeftOutNote;

        public IEnumerable<string> Titles => Cards.Select(card => card.Title);
    }
}
