using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

public class DialogLoadingWorkflowRetargetingTests
{
    [Fact]
    public async Task DialogLoading_TargetsTheDialogTheRunCaptured()
    {
        // Arrange
        DialogId dialogA = "dialog-a";

        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.SessionId = "session-retargeting";
        appState.User = WorkflowTestFactory.User();
        appState.Dialogs =
        [
            WorkflowTestFactory.Dialog("dialog-a", messagesCount: 150),
            WorkflowTestFactory.Dialog("dialog-b", messagesCount: 40),
        ];

        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 150 });

        // Act
        using (var host = WorkflowTestHost.Start(workflows => workflows.RegisterWorkflow<DialogLoadingWorkflow, DialogLoadingRun>()))
        {
            var conversation = appState.AllConversations.First(x => x.Id == dialogA);
            var workflowId = await host.Host.StartWorkflow(
                DialogLoadingWorkflow.WorkflowId,
                new DialogLoadingRun { AppState = appState, Conversation = conversation });

            await host.PublishWhenAwaitedAsync(nameof(MainDashboardWorkflow), appState.CircuitId, appState.CircuitId);
            await host.WaitForCompletionAsync(workflowId);
        }

        // Assert
        appState.Residency.GetStatistics(dialogA)!.Messages.Should().HaveCount(150);
        appState.Residency.HasMessageChunks(dialogA).Should().BeFalse();
        appState.Residency.GetExpectedChunkCount(dialogA).Should().Be(0);
        appState.Residency.GetLoadedCursor(dialogA).Should().Be(new LoadedCursor(150, "150"));

        provider.MessageDownloadParameters.Should().OnlyContain(p => p.InputPeer.Id == "dialog-a-user");

        // Two later loads must evict the run's dialog from the residency LRU.
        WorkflowTestFactory.RegisterLoadedDialog(appState, "dialog-c");
        WorkflowTestFactory.RegisterLoadedDialog(appState, "dialog-d");
        appState.Residency.HasAssembledMessages(dialogA).Should().BeFalse();
    }
}
