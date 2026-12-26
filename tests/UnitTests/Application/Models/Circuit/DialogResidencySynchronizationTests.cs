using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Reflection;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Circuit;

public class DialogResidencySynchronizationTests
{
    [Fact]
    public void DialogLoadingCollections_AreNotExposedAsPublicProperties()
    {
        // Arrange & Act
        string[] encapsulated =
        [
            "Statistics", "ChannelStatistics", "MessageChunks", "ExpectedMessageChunks",
            "ExpectedNetworkChunks", "EmptyConversations", "ChatRosters", "StartedWorkflowIds",
        ];

        // Assert
        foreach (var owner in (Type[])[typeof(ScopedAppState), typeof(DialogResidency)])
            foreach (var name in encapsulated)
                owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance)
                    .Should().BeNull($"{owner.Name}.{name} must stay encapsulated behind lock-holding accessors");
    }

    [Fact]
    public async Task Accessors_UnderConcurrentPublishAndRead_DoNotThrow()
    {
        // Arrange
        var appState = new ScopedAppState();
        var ids = Enumerable.Range(0, 32).Select(i => (DialogId)$"dialog-{i}").ToArray();
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(10));

        var writer = Task.Run(() =>
        {
            for (var i = 0; i < 5000 && !cts.IsCancellationRequested; i++)
            {
                var id = ids[i % ids.Length];
                appState.Residency.TryClaimMessageChunks(id);
                appState.Residency.AppendMessageChunk(id, new MessageChunk([]));
                appState.Residency.SetExpectedChunks(id, i, i);
                appState.Residency.MarkMessagesAssembled(id);
                appState.Residency.PublishStatistics(id, null!, new DtoChatRoster());
                appState.Residency.MarkEmptyConversation(id, EmptyConversationKind.NoMessages);
                appState.Residency.MarkLoadStarted(id);
                appState.Residency.ReleaseChunks(id);
                appState.Residency.ClearDialogLoadState(id);
                appState.Residency.RegisterLoadedDialogAndEvict(id, default);
                if (i % 500 == 0)
                    appState.Residency.ClearCalculatedStatistics();
            }
        }, cancellationToken);

        var reader = Task.Run(() =>
        {
            for (var i = 0; i < 5000 && !cts.IsCancellationRequested; i++)
            {
                var id = ids[i % ids.Length];
                _ = appState.Residency.GetStatistics(id);
                _ = appState.Residency.HasStatistics(id);
                _ = appState.Residency.HasAssembledMessages(id);
                _ = appState.Residency.GetMessageChunks(id);
                _ = appState.Residency.GetLoadedChunkCount(id);
                _ = appState.Residency.HasMessageChunks(id);
                _ = appState.Residency.GetExpectedChunkCount(id);
                _ = appState.Residency.GetExpectedNetworkChunkCount(id);
                _ = appState.Residency.IsEmptyConversation(id);
                _ = appState.Residency.GetEmptyConversationKind(id);
                _ = appState.Residency.GetChatRoster(id);
                _ = appState.Residency.IsLoadStarted(id);
            }
        }, cancellationToken);

        // Act
        var act = async () => await Task.WhenAll(writer, reader);

        // Assert
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task WorkflowMarkers_UnderConcurrentMarkAndRead_KeepEveryMark()
    {
        // Arrange
        var appState = new ScopedAppState();
        var workflowIds = Enumerable.Range(0, 2000).Select(i => $"workflow-{i}").ToArray();
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(10));

        var writers = Enumerable.Range(0, 2).Select(offset => Task.Run(() =>
        {
            for (var i = offset; i < workflowIds.Length && !cts.IsCancellationRequested; i += 2)
                appState.MarkWorkflowStarted(workflowIds[i]);
        }, cancellationToken));

        var reader = Task.Run(() =>
        {
            for (var i = 0; i < workflowIds.Length && !cts.IsCancellationRequested; i++)
                _ = appState.IsWorkflowStarted(workflowIds[i]);
        }, cancellationToken);

        // Act
        var act = async () => await Task.WhenAll([.. writers, reader]);

        // Assert
        await act.Should().NotThrowAsync();
        workflowIds.Should().OnlyContain(id => appState.IsWorkflowStarted(id));
    }
}
