using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Middlewares;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class UserMessagesStepTests
{
    [Fact]
    public async Task HandleAsync_WhenMessagesAreCached_LoadsChunkWithoutProviderCall()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-cache");
        var cachedMessages = new[] { WorkflowTestFactory.Message("cached") };
        cache.Seed($"{dialog.Id}:0", CacheConstants.MessagesStoreName, cachedMessages);
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        appState.Residency.TryClaimMessageChunks(dialog.Id);
        var step = new UserMessagesStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog), ChunkIndex = 0 };
        var middleware = new WorkflowStepCachingMiddleware();

        // Act
        await middleware.HandleAsync(new FakeStepExecutionContext(appState), step, () => step.RunAsync(new FakeStepExecutionContext(appState)));

        // Assert
        provider.GetRequestedMessagesCalls.Should().Be(0);
        step.Chunk.Should().ContainSingle().Which.MessageId.Should().Be("cached");
        appState.Residency.GetMessageChunks(dialog.Id).Should().ContainSingle().Which.Should().ContainSingle().Which.MessageId.Should().Be("cached");
    }

    [Fact]
    public async Task RunAsync_WhenCacheMiss_CallsProviderWithDownloadParameters()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var dialog = WorkflowTestFactory.Dialog("dialog-fetch");
        provider.RequestedMessagesHandler = (_, _) => Task.FromResult<IReadOnlyCollection<DtoMessage>>([WorkflowTestFactory.Message("fresh")]);
        var appState = WorkflowTestFactory.State(provider);
        appState.Residency.TryClaimMessageChunks(dialog.Id);
        var step = new UserMessagesStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog), ChunkIndex = 2 };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetRequestedMessagesCalls.Should().Be(1);
        provider.MessageDownloadParameters.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            LastMessageId = dialog.LastMessageId,
            Offset = 2 * DialogLoadingWorkflow.MessageChunkSize,
            // The descriptor builds the private peer from the recipient (id == dialog id in production).
            InputPeer = new { Id = dialog.Recipient!.Id.Id, AccessHash = dialog.Recipient.AccessHash },
        });
        appState.Residency.GetMessageChunks(dialog.Id).Should().ContainSingle().Which.Should().ContainSingle().Which.MessageId.Should().Be("fresh");
    }

    [Fact]
    public async Task RunAsync_ForGroup_CallsProviderWithChatPeer()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var chat = WorkflowTestFactory.Chat("chat-77");
        chat.LastMessageId = "8000";
        provider.RequestedMessagesHandler = (_, _) => Task.FromResult<IReadOnlyCollection<DtoMessage>>([WorkflowTestFactory.Message("g1")]);
        var appState = WorkflowTestFactory.State(provider);
        appState.Residency.TryClaimMessageChunks(chat.Id);
        var step = new UserMessagesStep { AppState = appState, Conversation = ConversationDescriptor.FromChat(chat), ChunkIndex = 1 };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert: a group fetches against the Chat peer (no recipient, no access hash).
        provider.GetRequestedMessagesCalls.Should().Be(1);
        provider.MessageDownloadParameters.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            LastMessageId = "8000",
            Offset = 1 * DialogLoadingWorkflow.MessageChunkSize,
            InputPeer = new { Id = "chat-77", PeerType = DtoInputPeerType.Chat, AccessHash = (string?)null },
        });
        appState.Residency.GetMessageChunks(chat.Id).Should().ContainSingle().Which.Should().ContainSingle().Which.MessageId.Should().Be("g1");
    }

    [Fact]
    public async Task RunAsync_WhenProviderReturnsEmptyMessages_AddsEmptyChunk()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var dialog = WorkflowTestFactory.Dialog("dialog-empty");
        provider.RequestedMessagesHandler = (_, _) => Task.FromResult<IReadOnlyCollection<DtoMessage>>([]);
        var appState = WorkflowTestFactory.State(provider);
        appState.Residency.TryClaimMessageChunks(dialog.Id);
        var step = new UserMessagesStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        step.GetStepResult().Should().BeEquivalentTo(Array.Empty<DtoMessage>());
        appState.Residency.GetMessageChunks(dialog.Id).Should().ContainSingle().Which.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_WhenCancellationIsRequested_PropagatesCancellationAndDoesNotUpdateState()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var provider = new FakeDataProvider
        {
            RequestedMessagesHandler = (_, _) => Task.FromResult<IReadOnlyCollection<DtoMessage>>(
                [WorkflowTestFactory.Message("unexpected")]),
        };
        var dialog = WorkflowTestFactory.Dialog("dialog-cancel");
        var appState = WorkflowTestFactory.State(provider);
        appState.Residency.TryClaimMessageChunks(dialog.Id);
        var step = new UserMessagesStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        var act = () => step.RunAsync(new FakeStepExecutionContext(appState, cts.Token));

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        provider.GetRequestedMessagesCalls.Should().Be(0);
        step.Chunk.Should().BeNull();
        appState.Residency.GetMessageChunks(dialog.Id).Should().BeEmpty();
    }
}
