using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

using Xunit;

using static MultiMessengerAnalytics.Application.Navigation.DialogStatTabKeys;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

/// <summary>Every tab a chat's page offers, rendered for every shape of conversation under every source that can show it.
/// A class per shape and per half of the sources lets them run side by side.</summary>
public static class DialogTabRenderMatrixTests
{
    public sealed class RichPrivateChat
    {
        public static TheoryData<string> Sources { get; } = SourcesOf(MatrixConversations.RichPrivateChat, Knowledges.Whole);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabItOffers_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.RichPrivateChat, source);
    }

    public sealed class RichPrivateChatWithoutOneKind
    {
        public static TheoryData<string> Sources { get; } = SourcesOf(MatrixConversations.RichPrivateChat, Knowledges.AllButOne);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabReadingTheKind_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.RichPrivateChat, source);
    }

    public sealed class SmallGroup
    {
        public static TheoryData<string> Sources { get; } = SourcesOf(MatrixConversations.SmallGroup, Knowledges.Whole);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabItOffers_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.SmallGroup, source);
    }

    public sealed class SmallGroupWithoutOneKind
    {
        public static TheoryData<string> Sources { get; } = SourcesOf(MatrixConversations.SmallGroup, Knowledges.AllButOne);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabReadingTheKind_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.SmallGroup, source);
    }

    public sealed class LargeGroup
    {
        public static TheoryData<string> Sources { get; } = SourcesOf(MatrixConversations.LargeGroup, Knowledges.Whole);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabItOffers_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.LargeGroup, source);
    }

    public sealed class LargeGroupWithoutOneKind
    {
        public static TheoryData<string> Sources { get; } = SourcesOf(MatrixConversations.LargeGroup, Knowledges.AllButOne);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabReadingTheKind_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.LargeGroup, source);
    }

    public sealed class ChatWithOneself
    {
        public static TheoryData<string> Sources { get; } = SourcesOf(MatrixConversations.ChatWithOneself, Knowledges.Whole);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabItOffers_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.ChatWithOneself, source);
    }

    public sealed class ChatWithOneselfWithoutOneKind
    {
        public static TheoryData<string> Sources { get; } = SourcesOf(MatrixConversations.ChatWithOneself, Knowledges.AllButOne);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabReadingTheKind_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.ChatWithOneself, source);
    }

    public sealed class Bot
    {
        public static TheoryData<string> Sources { get; } = SourcesOf(MatrixConversations.BotChat, Knowledges.Whole);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabItOffers_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.BotChat, source);
    }

    public sealed class BotWithoutOneKind
    {
        public static TheoryData<string> Sources { get; } = SourcesOf(MatrixConversations.BotChat, Knowledges.AllButOne);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabReadingTheKind_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.BotChat, source);
    }

    /// <summary>The conversations that tend to break rendering, the private chats and the groups apart.</summary>
    public sealed class EdgeCasePrivateChats
    {
        public static TheoryData<string, string> Combinations { get; } = EdgeCasesUnder(ConversationKinds.Private, Knowledges.Whole);

        [Theory]
        [MemberData(nameof(Combinations))]
        public Task EveryTabItOffers_Renders_AndNoneItRulesOutIsOffered(string edgeCase, string source) =>
            AssertRendersAsync(edgeCase, source);
    }

    public sealed class EdgeCasePrivateChatsWithoutOneKind
    {
        public static TheoryData<string, string> Combinations { get; } = EdgeCasesUnder(ConversationKinds.Private, Knowledges.AllButOne);

        [Theory]
        [MemberData(nameof(Combinations))]
        public Task EveryTabReadingTheKind_Renders_AndNoneItRulesOutIsOffered(string edgeCase, string source) =>
            AssertRendersAsync(edgeCase, source);
    }

    public sealed class EdgeCaseGroups
    {
        public static TheoryData<string, string> Combinations { get; } = EdgeCasesUnder(ConversationKinds.Groups, Knowledges.Whole);

        [Theory]
        [MemberData(nameof(Combinations))]
        public Task EveryTabItOffers_Renders_AndNoneItRulesOutIsOffered(string edgeCase, string source) =>
            AssertRendersAsync(edgeCase, source);
    }

    public sealed class EdgeCaseGroupsWithoutOneKind
    {
        public static TheoryData<string, string> Combinations { get; } = EdgeCasesUnder(ConversationKinds.Groups, Knowledges.AllButOne);

        [Theory]
        [MemberData(nameof(Combinations))]
        public Task EveryTabReadingTheKind_Renders_AndNoneItRulesOutIsOffered(string edgeCase, string source) =>
            AssertRendersAsync(edgeCase, source);
    }

    public sealed class InADemo
    {
        [Theory]
        [InlineData(MatrixConversations.RichPrivateChat)]
        [InlineData(MatrixConversations.LargeGroup)]
        public Task EveryTabItOffers_Renders_AndLinksToNoClosedPage(string shape) =>
            AssertRendersAsync(shape, Knowledges.OfTheDemo, isDemo: true);
    }

    public sealed class Exceptions
    {
        [Fact]
        public async Task EveryException_StillFires()
        {
            foreach (var exception in TabMatrixExceptions.Of(MatrixConversations.DialogShapes))
                foreach (var (shape, source) in exception.Combinations)
                    (await ProblemsAsync(shape, source)).Should()
                        .Contain(problem => exception.Excuses(problem), $"{exception.Reason} is excused for {shape} under {source}");
        }
    }

    private static TheoryData<string> SourcesOf(string shape, IEnumerable<Knowledge> knowledges) =>
        Knowledges.NamesFor(MatrixConversations.KindOf(shape), knowledges);

    private static TheoryData<string, string> EdgeCasesUnder(ConversationKinds kind, IEnumerable<Knowledge> knowledges) =>
    [
        .. from edge in MatrixConversations.EdgeCaseShapes
           where MatrixConversations.KindOf(edge) == kind
           from knowledge in knowledges
           where knowledge.Offers(kind)
           select (edge, knowledge.Name),
    ];

    /// <summary>The tabs a source without the kind never offers, whatever the conversation.</summary>
    private static readonly IReadOnlyDictionary<ProviderData, string[]> HiddenWithout = new Dictionary<ProviderData, string[]>
    {
        [ProviderData.Edits] = [EditStatsTabKey],
        [ProviderData.Calls] = [CallsTabKey],
        [ProviderData.Forwards] = [ForwardStatsTabKey],
        [ProviderData.Reactions] = [ReactionStatsTabKey, ReactionInsightsTabKey],
        [ProviderData.ReplyLinks] = [InteractionNetworkTabKey, GroupStructureTabKey],
        [ProviderData.RosterJoins] = [GroupInvitesTabKey],
    };

    private static readonly string[] GroupOnly = [MembersTabKey, InteractionsTabKey, SessionCompanionsTabKey, InfluenceTabKey];
    private static readonly string[] NotWithABot = [ConversationsTabKey, DayStartersTabKey, RelationshipTrendsTabKey];
    private static readonly string[] NotWithOneself = [WordComparisonTabKey, InitiativeTabKey, BalanceTabKey, CallsTabKey];

    private static async Task AssertRendersAsync(string shape, string source, bool isDemo = false) =>
        TabMatrixExceptions.Unexcused(await ProblemsAsync(shape, source, isDemo)).Should().BeEmpty();

    private static async Task<IReadOnlyList<TabProblem>> ProblemsAsync(string shape, string knowledgeName, bool isDemo = false)
    {
        var knowledge = Knowledges.Named(knowledgeName);
        var conversation = await MatrixConversations.DialogAsync(shape);
        var analysis = await conversation.AnalyzeAsync(knowledge);
        var appState = await conversation.SessionAsync(knowledge);
        var matrix = new TabRenderMatrix(shape, knowledge, isDemo);
        var visible = DialogStatTabs.VisibleFor(analysis, appState.OwnerUserId, showDebug: true);

        foreach (var offered in LeafTab.KeysOf(visible).Intersect(RuledOut(analysis, knowledge, appState.OwnerUserId)))
            matrix.Add(offered, "is offered though the conversation or its source rules it out");

        await using (var host = new TabRenderHost(appState, isDemo))
        {
            var parameters = new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = analysis };
            var cascades = PageCascades(conversation.Id, analysis, visible, appState.StatisticsTodayOf(analysis));
            foreach (var tab in matrix.ToRender(LeafTab.Of(visible, tab => tab.Title)))
                await matrix.RenderAsync(host, tab, parameters, cascades, analysis.Tells);
        }

        return matrix.Problems;
    }

    private static IEnumerable<string> RuledOut(DialogAnalysisResult analysis, Knowledge knowledge, string? ownerUserId)
    {
        foreach (var (kind, keys) in HiddenWithout)
            if (!knowledge.Profile.Data.HasFlag(kind))
                foreach (var key in keys)
                    yield return key;

        if (!knowledge.Profile.Data.HasFlag(ProviderData.ReplyLinks) && !knowledge.Profile.Data.HasFlag(ProviderData.Reactions))
            yield return InfluenceTabKey;

        if (analysis.DialogKind != DialogKind.Group)
            foreach (var key in GroupOnly)
                yield return key;

        if (analysis.IsBotDialog)
            foreach (var key in NotWithABot)
                yield return key;

        if (SavedMessages.Is(analysis, ownerUserId))
            foreach (var key in NotWithOneself)
                yield return key;
    }

    /// <summary>What the chat's page cascades to its tabs over the whole history.</summary>
    private static IReadOnlyList<Cascade> PageCascades(
        string dialogId, DialogAnalysisResult analysis, IReadOnlyList<StatTabDefinition> visible, DateOnly today)
    {
        var links = new StatTabLinks(dialogId, visible, AnalysisPeriod.AllTime);
        List<Cascade> cascades =
        [
            Cascade.Of(CascadeNames.MemberColors, new MemberColors(analysis, new GroupPresentationContext(analysis).UserColorMap)),
            Cascade.Of(CascadeNames.StatTabLinks, links),
            Cascade.Of(CascadeNames.PageTabs, links.Tree),
            Cascade.Of(CascadeNames.ShownPeriod, new ShownPeriod(AnalysisPeriod.AllTime, today)),
            Cascade.Of(CascadeNames.WholeHistory, analysis),
            Cascade.Of(CascadeNames.StatTabFlips, new StatTabFlips()),
            Cascade.Of(CascadeNames.CardViews, new CardViews()),
        ];
        if (analysis.DialogKind == DialogKind.Group)
            cascades.Add(Cascade.Of(CascadeNames.MemberProfileLinks, new MemberProfileLinks(
                dialogId, AnalysisPeriod.AllTime, analysis.ParticipantsStatistics.Select(member => member.MemberId), _ => { })));

        return cascades;
    }
}
