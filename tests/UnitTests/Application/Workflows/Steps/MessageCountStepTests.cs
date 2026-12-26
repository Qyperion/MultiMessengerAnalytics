using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class MessageCountStepTests
{
    [Fact]
    public async Task RunAsync_WhenProviderPresent_RefreshesCountAndNewestIdAndUpdatesCache()
    {
        // Arrange
        var provider = new FakeDataProvider
        {
            LastMessageContainerHandler = (_, _) => Task.FromResult(new DtoMessagesContainer
            {
                Count = 1234,
                Messages = [WorkflowTestFactory.Message("9001")],
            }),
        };
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-refresh", messagesCount: 1000);
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessagesCount);
        var step = new MessageCountStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetLastMessageContainerCalls.Should().Be(1);
        dialog.MessagesCount.Should().Be(1234);
        dialog.LastMessageId.Should().Be("9001");
        cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Store == CacheConstants.MessagesCountStoreName && (int)entry.Entry == 1234);
    }

    [Fact]
    public async Task RunAsync_ForGroup_BuildsChatPeerAndWritesCountAndCursorThroughToChat()
    {
        // Arrange
        var provider = new FakeDataProvider
        {
            LastMessageContainerHandler = (_, _) => Task.FromResult(new DtoMessagesContainer
            {
                Count = 555,
                Messages = [WorkflowTestFactory.Message("7777")],
            }),
        };
        var chat = WorkflowTestFactory.Chat("chat-99");
        var appState = WorkflowTestFactory.State(provider);
        var step = new MessageCountStep { AppState = appState, Conversation = ConversationDescriptor.FromChat(chat) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetLastMessageContainerCalls.Should().Be(1);
        provider.CountInputPeers.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Id = "chat-99",
            PeerType = DtoInputPeerType.Chat,
            AccessHash = (string?)null,
        });
        // Written through to the live chat so a freshly-rebuilt descriptor sees them in the next step.
        chat.MessagesCount.Should().Be(555);
        chat.LastMessageId.Should().Be("7777");
    }

    [Fact]
    public async Task RunAsync_WritesTheNewestMessageDateThroughToTheListRow()
    {
        // Arrange
        var newestDate = new DateTime(2026, 10, 5, 18, 30, 0, DateTimeKind.Utc);
        var newest = WorkflowTestFactory.Message("9001");
        newest.Date = newestDate;
        var provider = new FakeDataProvider
        {
            LastMessageContainerHandler = (_, _) => Task.FromResult(new DtoMessagesContainer { Count = 1234, Messages = [newest] }),
        };
        var dialog = WorkflowTestFactory.Dialog("dialog-refresh", messagesCount: 1000);
        dialog.LastMessageDate = new DateTime(2026, 7, 9, 17, 16, 0, DateTimeKind.Utc);
        var appState = WorkflowTestFactory.State(provider);
        var step = new MessageCountStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        dialog.LastMessageDate.Should().Be(newestDate);
    }

    [Fact]
    public async Task RunAsync_WhenProviderReturnsNoMessage_KeepsTheListedCursorAndDate()
    {
        // Arrange
        var listedDate = new DateTime(2026, 7, 9, 17, 16, 0, DateTimeKind.Utc);
        var provider = new FakeDataProvider
        {
            LastMessageContainerHandler = (_, _) => Task.FromResult(new DtoMessagesContainer { Count = 0, Messages = [] }),
        };
        var dialog = WorkflowTestFactory.Dialog("dialog-empty-response", messagesCount: 1000);
        dialog.LastMessageDate = listedDate;
        var appState = WorkflowTestFactory.State(provider);
        var step = new MessageCountStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        dialog.LastMessageId.Should().Be("last-dialog-empty-response");
        dialog.LastMessageDate.Should().Be(listedDate);
    }

    [Fact]
    public async Task RunAsync_ForGroup_CachesTheCountWhereTheGroupScoutReadsIt()
    {
        // Arrange
        var provider = new FakeDataProvider
        {
            LastMessageContainerHandler = (_, _) => Task.FromResult(new DtoMessagesContainer
            {
                Count = 555,
                Messages = [WorkflowTestFactory.Message("7777")],
            }),
        };
        var cache = new FakeCacheService();
        var chat = WorkflowTestFactory.Chat("chat-99");
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessagesCount);
        var step = new MessageCountStep { AppState = appState, Conversation = ConversationDescriptor.FromChat(chat) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Id == "chat-99" && entry.Store == CacheConstants.GroupMessagesCountStoreName && (int)entry.Entry == 555);
    }
}
