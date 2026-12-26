using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

public class ConversationsRefreshWorkflowTests
{
    [Fact]
    public async Task Refresh_SwapsInTheFreshList_RescoutsOnlyTheListsAlreadyScouted_AndUnlocksThePages()
    {
        // Arrange: only the groups page was opened in this circuit, so only its scout has started.
        var provider = new FakeDataProvider
        {
            UserConversationsHandler = _ => Task.FromResult(new DtoUserConversations
            {
                Dialogs = [new DtoDialog { Id = "user-1", Recipient = WorkflowTestFactory.User("user-1"), LastMessageId = "20" }],
                Chats = [WorkflowTestFactory.Chat("chat-1")],
                Channels = [WorkflowTestFactory.Channel("channel-1")],
            }),
        };
        provider.CountHandlers.Enqueue((_, _) => Task.FromResult(321));

        var appState = WorkflowTestFactory.State(provider);
        var retiredDialog = WorkflowTestFactory.Dialog("user-1");
        appState.Dialogs = [retiredDialog];
        appState.DialogScoutingQueue.AddLast(retiredDialog);
        appState.Chats = [WorkflowTestFactory.Chat("chat-1", messagesCount: 5)];
        appState.MarkWorkflowStarted(GroupListWorkflow.WorkflowId);

        // Act
        var started = await RunRefreshAsync(appState);

        // Assert
        started.Should().BeTrue();
        appState.IsRefreshingConversations.Should().BeFalse();
        appState.ConversationsFetchedAtUtc.Should().NotBeNull();

        var dialog = appState.Dialogs.Should().ContainSingle().Subject;
        dialog.LastMessageId.Should().Be("20");
        dialog.Recipient!.Photo!.PhotoSrc.Should().Be("avatar");
        dialog.MessagesCount.Should().BeNull("the private scout never started, so its page starts it over the new list");
        appState.DialogScoutingQueue.Should().ContainSingle().Which.Should().BeSameAs(dialog);

        appState.Chats.Should().ContainSingle().Which.MessagesCount.Should().Be(321);
        appState.Channels.Should().ContainSingle().Which.MessagesCount.Should().BeNull();
        provider.CountInputPeers.Should().ContainSingle().Which.PeerType.Should().Be(DtoInputPeerType.Chat);
    }

    [Fact]
    public async Task Refresh_WhileAScoutStillHoldsTheOldList_DoesNotStart()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.IsChannelScouting = true;

        // Act
        var started = await RunRefreshAsync(appState);

        // Assert
        started.Should().BeFalse();
        appState.IsRefreshingConversations.Should().BeFalse();
        provider.GetUserConversationsCalls.Should().Be(0);
    }

    [Fact]
    public async Task RefreshConversationsAsync_ProviderWithoutLiveUpdates_IsRefused()
    {
        // Arrange
        var provider = new FakeDataProvider { Capabilities = ProviderSets.AllCapabilities & ~ProviderCapabilities.LiveUpdates };
        var appState = WorkflowTestFactory.State(provider);

        // Act
        var started = await RunRefreshAsync(appState);

        // Assert
        started.Should().BeFalse();
        appState.IsRefreshingConversations.Should().BeFalse();
        provider.GetUserConversationsCalls.Should().Be(0);
    }

    private static async Task<bool> RunRefreshAsync(ScopedAppState appState)
    {
        using var host = WorkflowTestHost.Start(workflows => workflows.RegisterWorkflow<ConversationsRefreshWorkflow, ScopedAppState>());

        // The refresh path never reaches the summary store, which only the global run reads.
        var orchestrator = new WorkflowOrchestrator(host.Host, globalSummaryStore: null!);
        var started = await orchestrator.RefreshConversationsAsync(appState);
        if (started)
            await host.WaitUntilAsync(() => !appState.IsRefreshingConversations, "the refresh to finish");

        host.StepErrors.Should().BeEmpty();
        return started;
    }
}
