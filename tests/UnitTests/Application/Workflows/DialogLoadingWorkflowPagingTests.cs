using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

public class DialogLoadingWorkflowPagingTests
{
    [Theory]
    [InlineData(DialogLoadingWorkflow.MessageChunkSize - 1, 1)]
    [InlineData(DialogLoadingWorkflow.MessageChunkSize, 1)]
    [InlineData(2 * DialogLoadingWorkflow.MessageChunkSize, 2)]
    [InlineData(2 * DialogLoadingWorkflow.MessageChunkSize + 1, 3)]
    public async Task DialogLoading_LoadsEveryMessage_AskingOnlyForThePagesThatHoldThem(int messages, int pages)
    {
        // Arrange
        DialogId dialog = "dialog-a";
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.SessionId = "session-paging";
        appState.User = WorkflowTestFactory.User();
        appState.Dialogs = [WorkflowTestFactory.Dialog(dialog.Id, messagesCount: messages)];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { [dialog.Id] = messages });

        // Act
        using (var host = WorkflowTestHost.Start(workflows => workflows.RegisterWorkflow<DialogLoadingWorkflow, DialogLoadingRun>()))
        {
            var workflowId = await host.Host.StartWorkflow(
                DialogLoadingWorkflow.WorkflowId,
                new DialogLoadingRun { AppState = appState, Conversation = appState.AllConversations.First(x => x.Id == dialog) });
            await host.PublishWhenAwaitedAsync(nameof(MainDashboardWorkflow), appState.CircuitId, appState.CircuitId);
            await host.WaitForCompletionAsync(workflowId);
        }

        // Assert
        appState.Residency.GetStatistics(dialog)!.Messages.Should().HaveCount(messages);
        provider.GetRequestedMessagesCalls.Should().Be(pages);
    }
}
