using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Channels;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Channels;

/// <summary>Every tab a channel's page offers, rendered for a signed and an unsigned channel under every source that has
/// channels.</summary>
public static class ChannelTabRenderMatrixTests
{
    public sealed class SignedChannel
    {
        public static TheoryData<string> Sources { get; } = Knowledges.NamesFor(ConversationKinds.Channels, Knowledges.Every);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabItOffers_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.SignedChannel, source);
    }

    public sealed class UnsignedChannel
    {
        public static TheoryData<string> Sources { get; } = Knowledges.NamesFor(ConversationKinds.Channels, Knowledges.Every);

        [Theory]
        [MemberData(nameof(Sources))]
        public Task EveryTabItOffers_Renders_AndNoneItRulesOutIsOffered(string source) =>
            AssertRendersAsync(MatrixConversations.UnsignedChannel, source);
    }

    public sealed class InADemo
    {
        [Fact]
        public Task EveryTabItOffers_Renders_AndLinksToNoClosedPage() =>
            AssertRendersAsync(MatrixConversations.SignedChannel, Knowledges.OfTheDemo, isDemo: true);
    }

    public sealed class Exceptions
    {
        [Fact]
        public async Task EveryException_StillFires()
        {
            foreach (var exception in TabMatrixExceptions.Of(MatrixConversations.ChannelShapes))
                foreach (var (shape, source) in exception.Combinations)
                    (await ProblemsAsync(shape, source)).Should()
                        .Contain(problem => exception.Excuses(problem), $"{exception.Reason} is excused for {shape} under {source}");
        }
    }

    private static async Task AssertRendersAsync(string shape, string source, bool isDemo = false) =>
        TabMatrixExceptions.Unexcused(await ProblemsAsync(shape, source, isDemo)).Should().BeEmpty();

    private static async Task<IReadOnlyList<TabProblem>> ProblemsAsync(string shape, string source, bool isDemo = false)
    {
        var knowledge = Knowledges.Named(source);
        var channel = await MatrixConversations.ChannelAsync(shape);
        var analysis = channel.AnalyzeChannel(knowledge);
        var appState = await channel.SessionAsync(knowledge);
        var matrix = new TabRenderMatrix(shape, knowledge, isDemo);
        var visible = ChannelStatTabs.VisibleFor(analysis, showDebug: true);

        if (!analysis.Authors.HasSignatures && visible.Any(tab => tab.ComponentType == typeof(ChannelAuthorsTab)))
            matrix.Add(nameof(ChannelAuthorsTab), "is offered though no post is signed");

        await using (var host = new TabRenderHost(appState, isDemo))
        {
            var parameters = new Dictionary<string, object> { [nameof(ChannelTabBase.Statistics)] = analysis };
            Cascade[] cascades =
            [
                Cascade.Of(CascadeNames.StatTabFlips, new StatTabFlips()),
                Cascade.Of(CascadeNames.PageTabs, PageTabLink.TreeOf(visible, tab => tab.Title, (tab, _) => $"?tab={tab}")),
            ];
            foreach (var tab in matrix.ToRender(LeafTab.Of(visible, tab => tab.Title)))
                await matrix.RenderAsync(host, tab, parameters, cascades, analysis.Tells);
        }

        return matrix.Problems;
    }
}
