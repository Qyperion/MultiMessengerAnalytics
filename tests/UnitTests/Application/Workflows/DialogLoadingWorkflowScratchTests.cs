using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

public class DialogLoadingWorkflowScratchTests
{
    [Fact]
    public async Task DialogLoading_WhileAnotherLoadHoldsTheScratch_WaitsThenLoadsInFull()
    {
        // Arrange
        DialogId dialogA = "dialog-a";

        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.SessionId = "session-scratch";
        appState.User = WorkflowTestFactory.User();
        appState.Dialogs = [WorkflowTestFactory.Dialog("dialog-a", messagesCount: 150)];

        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 150 });

        // A global run (or an earlier open) is loading this chat when the page starts its own load.
        appState.Residency.TryClaimMessageChunks(dialogA);
        var holdersList = appState.Residency.GetMessageChunks(dialogA);

        int lastMessageCallsWhileWaiting;
        int downloadCallsWhileWaiting;
        IReadOnlyList<MessageChunk>? listWhileWaiting;

        // Act
        using (var host = WorkflowTestHost.Start(workflows => workflows.RegisterWorkflow<DialogLoadingWorkflow, DialogLoadingRun>()))
        {
            var conversation = appState.AllConversations.First(x => x.Id == dialogA);
            var workflowId = await host.Host.StartWorkflow(
                DialogLoadingWorkflow.WorkflowId,
                new DialogLoadingRun { AppState = appState, Conversation = conversation });

            await host.PublishWhenAwaitedAsync(nameof(MainDashboardWorkflow), appState.CircuitId, appState.CircuitId);

            await host.WaitForSleepingStepAsync(workflowId);

            lastMessageCallsWhileWaiting = provider.GetLastMessageContainerCalls;
            downloadCallsWhileWaiting = provider.GetRequestedMessagesCalls;
            listWhileWaiting = appState.Residency.GetMessageChunks(dialogA);

            appState.Residency.ReleaseChunks(dialogA);

            await host.WaitForCompletionAsync(workflowId);
        }

        // Assert
        lastMessageCallsWhileWaiting.Should().Be(0);
        downloadCallsWhileWaiting.Should().Be(0);
        listWhileWaiting.Should().BeSameAs(holdersList).And.BeEmpty();

        appState.Residency.GetStatistics(dialogA)!.Messages.Should().HaveCount(150);
        appState.Residency.HasMessageChunks(dialogA).Should().BeFalse();
    }
}
