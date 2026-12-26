using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using WorkflowCore.Interface;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class WorkflowOrchestratorReloadTests
{
    [Fact]
    public async Task HasNewMessagesAsync_WhenTheListCaughtUpButTheSnapshotIsOlder_ReportsNewMessages()
    {
        // Arrange: loaded at 150 messages; the provider and the refreshed list both say 160.
        var dialog = WorkflowTestFactory.Dialog("dialog-a", messagesCount: 160);
        dialog.LastMessageId = "160";
        var appState = StateReporting(count: 160, newestMessageId: "160");
        var conversation = ConversationDescriptor.FromDialog(dialog);
        WorkflowTestFactory.RegisterLoadedDialog(appState, conversation.ResidencyKey, new LoadedCursor(150, "150"));

        // Act
        var hasNewMessages = await WorkflowOrchestrator.HasNewMessagesAsync(appState, conversation);

        // Assert
        hasNewMessages.Should().BeTrue();
    }

    [Fact]
    public async Task HasNewMessagesAsync_WhenTheSnapshotMatchesTheProvider_ReusesItEvenIfTheListRowIsNotScoutedYet()
    {
        // Arrange: a refresh replaced the row and its count has not been re-scouted, but nothing new arrived.
        var dialog = WorkflowTestFactory.Dialog("dialog-a", messagesCount: null);
        dialog.LastMessageId = "150";
        var appState = StateReporting(count: 150, newestMessageId: "150");
        var conversation = ConversationDescriptor.FromDialog(dialog);
        WorkflowTestFactory.RegisterLoadedDialog(appState, conversation.ResidencyKey, new LoadedCursor(150, "150"));

        // Act
        var hasNewMessages = await WorkflowOrchestrator.HasNewMessagesAsync(appState, conversation);

        // Assert
        hasNewMessages.Should().BeFalse();
    }

    [Fact]
    public async Task HasNewMessagesAsync_ProviderWithoutLiveUpdates_ReusesTheSnapshotWithoutAsking()
    {
        // Arrange: the provider would report a newer message, but its history cannot move after it was read.
        var dialog = WorkflowTestFactory.Dialog("dialog-a", messagesCount: 150);
        dialog.LastMessageId = "150";
        var appState = StateReporting(count: 160, newestMessageId: "160");
        var provider = (FakeDataProvider)appState.Services.DataProvider!;
        provider.Capabilities = ProviderSets.AllCapabilities & ~ProviderCapabilities.LiveUpdates;
        var conversation = ConversationDescriptor.FromDialog(dialog);
        WorkflowTestFactory.RegisterLoadedDialog(appState, conversation.ResidencyKey, new LoadedCursor(150, "150"));

        // Act
        var hasNewMessages = await WorkflowOrchestrator.HasNewMessagesAsync(appState, conversation);

        // Assert
        hasNewMessages.Should().BeFalse();
        provider.GetLastMessageContainerCalls.Should().Be(0);
    }

    [Fact]
    public async Task HasNewMessagesAsync_WhenOnlyTheCountMoved_ReportsNewMessages()
    {
        // Arrange: a deletion leaves the newest message in place and still invalidates the snapshot.
        var dialog = WorkflowTestFactory.Dialog("dialog-a", messagesCount: 149);
        dialog.LastMessageId = "150";
        var appState = StateReporting(count: 149, newestMessageId: "150");
        var conversation = ConversationDescriptor.FromDialog(dialog);
        WorkflowTestFactory.RegisterLoadedDialog(appState, conversation.ResidencyKey, new LoadedCursor(150, "150"));

        // Act
        var hasNewMessages = await WorkflowOrchestrator.HasNewMessagesAsync(appState, conversation);

        // Assert
        hasNewMessages.Should().BeTrue();
    }

    [Fact]
    public async Task AChatOpenedAgainWhileItLoads_StartsNoSecondLoad_ThoughAMessageCameSince_AndOnceLoadedDoes()
    {
        // Arrange
        var appState = StateReporting(count: 151, newestMessageId: "151");
        var provider = (FakeDataProvider)appState.Services.DataProvider!;
        var dialog = WorkflowTestFactory.Dialog("dialog-a", messagesCount: 150);
        dialog.LastMessageId = "150";
        appState.Dialogs = [dialog];
        var (orchestrator, host) = OrchestratorOverAHostThatNeverAnswers();

        // Act
        _ = orchestrator.StartDialogLoadingAsync(appState, "dialog-a");
        await orchestrator.StartDialogLoadingAsync(appState, "dialog-a").WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var (startsWhileLoading, checksWhileLoading) = (host.Calls.Count, provider.GetLastMessageContainerCalls);
        WorkflowTestFactory.RegisterLoadedDialog(appState, "dialog-a", new LoadedCursor(150, "150"));
        _ = orchestrator.StartDialogLoadingAsync(appState, "dialog-a");

        // Assert
        startsWhileLoading.Should().Be(1);
        checksWhileLoading.Should().Be(0);
        host.Calls.Should().HaveCount(2);
    }

    [Fact]
    public void AChatWhoseLoadFailed_LoadsAnew()
    {
        // Arrange
        var appState = StateReporting(count: 150, newestMessageId: "150");
        appState.Dialogs = [WorkflowTestFactory.Dialog("dialog-a", messagesCount: 150)];
        var (orchestrator, host) = OrchestratorOverAHostThatNeverAnswers();

        // Act
        _ = orchestrator.StartDialogLoadingAsync(appState, "dialog-a");
        appState.Residency.RecordLoadFailure("dialog-a", "boom");
        _ = orchestrator.StartDialogLoadingAsync(appState, "dialog-a");

        // Assert
        host.Calls.Should().HaveCount(2);
    }

    [Fact]
    public async Task HasNewMessagesAsync_WhenTheProviderDoesNotAnswerInTime_ReusesTheSnapshot()
    {
        // Arrange: a FLOOD_WAIT cooldown holds the call, and the Telegram call ignores cancellation.
        var dialog = WorkflowTestFactory.Dialog("dialog-a", messagesCount: 160);
        dialog.LastMessageId = "160";
        var provider = new FakeDataProvider
        {
            LastMessageContainerHandler = (_, _) => new TaskCompletionSource<DtoMessagesContainer>().Task,
        };
        var appState = WorkflowTestFactory.State(provider);
        var conversation = ConversationDescriptor.FromDialog(dialog);
        WorkflowTestFactory.RegisterLoadedDialog(appState, conversation.ResidencyKey, new LoadedCursor(150, "150"));

        // Act
        var hasNewMessages = await WorkflowOrchestrator.HasNewMessagesAsync(appState, conversation, TimeSpan.FromMilliseconds(50));

        // Assert
        hasNewMessages.Should().BeFalse();
    }

    // The workflow's start is asked for and never answered, so the load stays on its way until the test ends it.
    private static (WorkflowOrchestrator Orchestrator, RecordingProxy<IWorkflowHost> Host) OrchestratorOverAHostThatNeverAnswers()
    {
        var (host, record) = RecordingProxy<IWorkflowHost>.Create();
        return (new WorkflowOrchestrator(host, new GlobalSummaryStore(() => null)), record);
    }

    private static ScopedAppState StateReporting(int count, string newestMessageId)
    {
        var provider = new FakeDataProvider
        {
            LastMessageContainerHandler = (_, _) => Task.FromResult(new DtoMessagesContainer
            {
                Count = count,
                Messages = [WorkflowTestFactory.Message(newestMessageId)],
            }),
        };
        return WorkflowTestFactory.State(provider);
    }
}
