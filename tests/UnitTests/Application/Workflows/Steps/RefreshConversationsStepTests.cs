using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class RefreshConversationsStepTests
{
    private static readonly DateTime July = new(2026, 7, 9, 17, 16, 0, DateTimeKind.Utc);
    private static readonly DateTime October = new(2026, 10, 5, 18, 30, 0, DateTimeKind.Utc);

    [Fact]
    public async Task RunAsync_ReplacesAllThreeListsAndStampsTheFetchTime()
    {
        // Arrange
        var fresh = new DtoUserConversations
        {
            Dialogs = [Dialog("user-1", "20", October), Dialog("user-new", "1", October)],
            Chats = [Chat("chat-1", October)],
            Channels = [Channel("channel-1", "5", October)],
        };
        var appState = StateWith(fresh);
        appState.Dialogs = [Dialog("user-1", "10", July)];
        var before = DateTime.UtcNow;

        // Act
        await RunAsync(appState);

        // Assert
        appState.Dialogs.Select(dialog => dialog.Id.Id).Should().Equal("user-1", "user-new");
        appState.Dialogs[0].LastMessageDate.Should().Be(October);
        appState.Chats.Should().ContainSingle().Which.Id.Should().Be("chat-1");
        appState.Channels.Should().ContainSingle().Which.Id.Should().Be("channel-1");
        appState.ConversationsFetchedAtUtc.Should().NotBeNull().And.BeOnOrAfter(before);
        appState.IsConversationListLoaded.Should().BeTrue();
    }

    [Fact]
    public async Task RunAsync_WhenTheListIsCached_OverwritesTheStartupEntryWithTheStampedList()
    {
        // Arrange
        var cache = new FakeCacheService();
        var appState = StateWith(
            new DtoUserConversations { Dialogs = [Dialog("user-1", "20", October)] },
            cache,
            UserSettings.EnableCaching | UserSettings.CacheConversationsList);

        // Act
        await RunAsync(appState);

        // Assert
        var saved = cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Id == CacheConstants.ConversationsListEntryId && entry.Store == CacheConstants.ConversationsListStoreName).Subject;
        var list = saved.Entry.Should().BeOfType<DtoUserConversations>().Subject;
        list.Dialogs.Should().ContainSingle();
        list.FetchedAtUtc.Should().Be(appState.ConversationsFetchedAtUtc);
    }

    [Fact]
    public async Task RunAsync_WhenListCachingIsOff_DoesNotPersistTheList()
    {
        // Arrange
        var cache = new FakeCacheService();
        var appState = StateWith(
            new DtoUserConversations { Dialogs = [Dialog("user-1", "20", October)] },
            cache,
            UserSettings.EnableCaching);

        // Act
        await RunAsync(appState);

        // Assert
        cache.SavedEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_DropsCachedCountsOnlyForNewChatsAndChatsWithANewTopMessage()
    {
        // Arrange
        var cache = new FakeCacheService();
        foreach (var id in new[] { "user-same", "user-moved", "user-new" })
            cache.Seed(id, CacheConstants.MessagesCountStoreName, 100);
        foreach (var id in new[] { "chat-same", "chat-moved" })
            cache.Seed(id, CacheConstants.GroupMessagesCountStoreName, 100);
        foreach (var id in new[] { "channel-same", "channel-moved" })
            cache.Seed(id, CacheConstants.ChannelMessagesCountStoreName, 100);

        var fresh = new DtoUserConversations
        {
            Dialogs = [Dialog("user-same", "10", July), Dialog("user-moved", "11", October), Dialog("user-new", "1", October)],
            Chats = [Chat("chat-same", July), Chat("chat-moved", October)],
            Channels = [Channel("channel-same", "10", July), Channel("channel-moved", "11", October)],
        };
        var appState = StateWith(fresh, cache, UserSettings.EnableCaching | UserSettings.CacheMessagesCount);
        appState.Dialogs = [Dialog("user-same", "10", July), Dialog("user-moved", "10", July)];
        appState.Chats = [Chat("chat-same", July), Chat("chat-moved", July)];
        appState.Channels = [Channel("channel-same", "10", July), Channel("channel-moved", "10", July)];

        // Act
        await RunAsync(appState);

        // Assert
        (await CachedIdsAsync(cache, CacheConstants.MessagesCountStoreName)).Should().Equal("user-same");
        (await CachedIdsAsync(cache, CacheConstants.GroupMessagesCountStoreName)).Should().Equal("chat-same");
        (await CachedIdsAsync(cache, CacheConstants.ChannelMessagesCountStoreName)).Should().Equal("channel-same");
    }

    [Fact]
    public async Task RunAsync_RetiresTheQueuedDialogsOfTheOldList()
    {
        // Arrange
        var appState = StateWith(new DtoUserConversations { Dialogs = [Dialog("user-1", "20", October)] });
        var retired = Dialog("user-1", "10", July);
        appState.Dialogs = [retired];
        appState.DialogScoutingQueue.AddLast(retired);

        // Act
        await RunAsync(appState);

        // Assert
        appState.DialogScoutingQueue.Should().BeEmpty();
    }

    [Fact]
    public async Task QueueDialogScoutingStep_RebuildsTheQueueInsteadOfAppendingToIt()
    {
        // A refresh can run before the first scout drained the startup queue; appending would scout every dialog twice.

        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var dialog = Dialog("user-1", "10", July);
        appState.Dialogs = [dialog];
        appState.DialogScoutingQueue.AddLast(dialog);

        // Act
        await new QueueDialogScoutingStep { AppState = appState }.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.DialogScoutingQueue.Should().ContainSingle().Which.Should().BeSameAs(dialog);
    }

    [Fact]
    public async Task RunAsync_WhenTheFetchFails_KeepsTheCurrentListAndItsFetchTime()
    {
        // Arrange
        var provider = new FakeDataProvider
        {
            UserConversationsHandler = _ => Task.FromException<DtoUserConversations>(new InvalidOperationException("boom")),
        };
        var appState = WorkflowTestFactory.State(provider);
        var current = Dialog("user-1", "10", July);
        appState.Dialogs = [current];
        appState.ConversationsFetchedAtUtc = July;

        // Act
        var result = await new RefreshConversationsStep { AppState = appState }.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        result.Proceed.Should().BeTrue();
        appState.Dialogs.Should().ContainSingle().Which.Should().BeSameAs(current);
        appState.ConversationsFetchedAtUtc.Should().Be(July);
    }

    [Theory]
    [InlineData("10", "10", false)]
    [InlineData("10", "11", true)]
    public void HasTopMessageChanged_ComparesTheTopMessageIdWhenBothSidesListIt(string beforeId, string afterId, bool expected)
    {
        // Arrange
        var before = Dialog("user-1", beforeId, July);
        var after = Dialog("user-1", afterId, July);

        // Act & Assert
        RefreshConversationsStep.HasTopMessageChanged(before, after).Should().Be(expected);
    }

    [Fact]
    public void HasTopMessageChanged_ForAGroupOpenedEarlier_ComparesDatesBecauseTheListCarriesNoGroupId()
    {
        // The list never carries a basic group's id, so only dates compare, and equal dates are no new activity.

        // Arrange
        var opened = Chat("chat-1", July);
        opened.LastMessageId = "42";

        // Act & Assert
        RefreshConversationsStep.HasTopMessageChanged(opened, Chat("chat-1", July)).Should().BeFalse();
        RefreshConversationsStep.HasTopMessageChanged(opened, Chat("chat-1", October)).Should().BeTrue();
    }

    [Fact]
    public void HasTopMessageChanged_WithNothingToCompare_TreatsTheChatAsChanged()
    {
        // Arrange
        var before = new DtoChat { Id = "chat-1" };
        var after = new DtoChat { Id = "chat-1" };

        // Act & Assert
        RefreshConversationsStep.HasTopMessageChanged(before, after).Should().BeTrue();
    }

    private static ScopedAppState StateWith(DtoUserConversations fresh, FakeCacheService? cache = null, UserSettings settings = UserSettings.None)
    {
        var provider = new FakeDataProvider { UserConversationsHandler = _ => Task.FromResult(fresh) };
        return WorkflowTestFactory.State(provider, cache, settings);
    }

    private static Task RunAsync(ScopedAppState appState) =>
        new RefreshConversationsStep { AppState = appState }.RunAsync(new FakeStepExecutionContext(appState));

    private static async Task<IEnumerable<string>> CachedIdsAsync(FakeCacheService cache, string storeName) =>
        (await cache.GetAll("", storeName, TestContext.Current.CancellationToken)).Select(entry => entry.Id).Order(StringComparer.Ordinal);

    private static DtoDialog Dialog(string id, string lastMessageId, DateTime lastMessageDate) => new()
    {
        Id = id,
        Recipient = WorkflowTestFactory.User(id),
        LastMessageId = lastMessageId,
        LastMessageDate = lastMessageDate,
    };

    private static DtoChat Chat(string id, DateTime lastMessageDate) => new()
    {
        Id = id,
        Title = id,
        LastMessageDate = lastMessageDate,
    };

    private static DtoChannel Channel(string id, string lastMessageId, DateTime lastMessageDate) => new()
    {
        Id = id,
        AccessHash = "hash",
        Title = id,
        LastMessageId = lastMessageId,
        LastMessageDate = lastMessageDate,
    };
}
