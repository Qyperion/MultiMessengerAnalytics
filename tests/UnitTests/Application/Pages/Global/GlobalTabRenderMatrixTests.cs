using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

using System.Collections.Concurrent;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

/// <summary>Every tab of Global statistics, rendered for both scopes of the standard world under every source.</summary>
public static class GlobalTabRenderMatrixTests
{
    public sealed class PrivateChats
    {
        public static TheoryData<string> Sources { get; } = Knowledges.NamesFor(ConversationKinds.Private, Knowledges.Whole);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTab_Renders(string source) => AssertRendersAsync(DialogKind.Private, source);
    }

    /// <summary>A scope whose chats tell everything but one of them lacks a kind: the result tells what every chat
    /// told, while the other summaries still hold that kind.</summary>
    public sealed class PrivateChatsWithoutOneKind
    {
        public static TheoryData<string> Sources { get; } = Knowledges.NamesFor(ConversationKinds.Private, Knowledges.AllButOne);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabReadingTheKind_Renders(string source) => AssertRendersAsync(DialogKind.Private, source);
    }

    public sealed class Groups
    {
        public static TheoryData<string> Sources { get; } = Knowledges.NamesFor(ConversationKinds.Groups, Knowledges.Whole);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTab_Renders(string source) => AssertRendersAsync(DialogKind.Group, source);
    }

    public sealed class GroupsWithoutOneKind
    {
        public static TheoryData<string> Sources { get; } = Knowledges.NamesFor(ConversationKinds.Groups, Knowledges.AllButOne);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabReadingTheKind_Renders(string source) => AssertRendersAsync(DialogKind.Group, source);
    }

    public sealed class InADemo
    {
        [Theory]
        [InlineData(DialogKind.Private)]
        [InlineData(DialogKind.Group)]
        public Task EveryTab_Renders_AndLinksToNoClosedPage(DialogKind scope) =>
            AssertRendersAsync(scope, Knowledges.OfTheDemo, isDemo: true);
    }

    private static readonly ConcurrentDictionary<(DialogKind Scope, string Source), Lazy<Task<IReadOnlyList<ChatSummary>>>> SummaryCache = new();

    private static async Task AssertRendersAsync(DialogKind scope, string source, bool isDemo = false)
    {
        var knowledge = Knowledges.Named(source);
        var chats = await MatrixConversations.ScopeAsync(scope);
        var appState = await chats[0].SessionAsync(knowledge);
        var summaries = await SummariesAsync(scope, knowledge.LeftOut is null ? knowledge : Knowledges.All, chats, appState.OwnerUserId!);
        var result = new GlobalAnalysisResult(summaries, knownData: knowledge.KnownData, mediaTypes: knowledge.MediaTypes);
        var shape = $"Global {scope}";
        var matrix = new TabRenderMatrix(shape, knowledge, isDemo);

        await using (var host = new TabRenderHost(appState, isDemo))
        {
            var tabs = GlobalPage.Tabs;
            Cascade[] cascades = [Cascade.Of(CascadeNames.PageTabs, PageTabLink.TreeOf(tabs, tab => tab.Title, (tab, _) => $"?tab={tab}"))];
            foreach (var tab in matrix.ToRender(LeafTab.Of(tabs, tab => tab.Title)))
                await matrix.RenderAsync(host, tab, ParametersOf(tab, result, scope), cascades, result.Tells);
        }

        TabMatrixExceptions.Unexcused(matrix.Problems).Should().BeEmpty();
    }

    /// <summary>What the page hands each tab; the chat list was fetched on the scope's last active day.</summary>
    private static Dictionary<string, object> ParametersOf(LeafTab tab, GlobalAnalysisResult result, DialogKind scope)
    {
        var parameters = new Dictionary<string, object> { [nameof(GlobalTabBase.Result)] = result, [nameof(GlobalTabBase.Scope)] = scope };
        if (tab.Component == typeof(GlobalSignalsTab))
        {
            parameters[nameof(GlobalSignalsTabComponent.NewMessagesChatKeys)] = new HashSet<string>();
            parameters[nameof(GlobalSignalsTabComponent.ChatListDay)] = result.CorpusEnd?.Date!;
            parameters[nameof(GlobalSignalsTabComponent.RefreshChatList)] = EventCallback.Empty;
        }
        else if (tab.Component == typeof(GlobalChatsComparisonTab))
        {
            parameters[nameof(GlobalChatsComparisonTabComponent.ColumnKeys)] = ChatTableColumns.DefaultKeys(scope == DialogKind.Group);
            parameters[nameof(GlobalChatsComparisonTabComponent.CompareKeys)] = Array.Empty<string>();
        }

        return parameters;
    }

    /// <summary>Each chat summarized under the source, as a Global run under it keeps them.</summary>
    private static Task<IReadOnlyList<ChatSummary>> SummariesAsync(
        DialogKind scope, Knowledge knowledge, IReadOnlyList<MatrixConversation> chats, string ownerUserId) =>
        SummaryCache.GetOrAdd((scope, knowledge.Name), _ => new Lazy<Task<IReadOnlyList<ChatSummary>>>(async () =>
        {
            List<ChatSummary> summaries = [];
            foreach (var chat in chats)
            {
                var analysis = await chat.AnalyzeAsync(knowledge);
                summaries.Add(TestSupport.MockData.Summaries.Of(analysis, ownerUserId));
            }

            return summaries;
        })).Value;

    private sealed class GlobalPage : GlobalStatisticsComponent
    {
        public static IReadOnlyList<StatTabDefinition> Tabs => TabDefinitions;
    }
}
