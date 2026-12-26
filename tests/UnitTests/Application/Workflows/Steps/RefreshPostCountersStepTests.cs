using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

public class RefreshPostCountersStepTests
{
    private const UserSettings Caching = UserSettings.EnableCaching | UserSettings.CacheMessages;

    private static readonly DateTimeOffset RefreshMoment = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RunAsync_Channel_RefreshesWindowedCounters_PersistsChunkAndStampsRefreshInstant()
    {
        // Arrange
        var post = Post("10", RefreshMoment.UtcDateTime.AddDays(-1), views: 100, forwards: 2, comments: 1);
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, _, _) => Task.FromResult<IReadOnlyList<DtoMessageCounters>>(
                [new DtoMessageCounters("10", 250, 9, 4)]),
        };
        var (appState, conversation, cache) = ChannelState(provider, [post]);
        var step = new RefreshPostCountersStep(new FakeTimeProvider(RefreshMoment)) { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessageCountersCalls.Should().Be(1);
        provider.MessageCounterBatches.Should().ContainSingle().Which.Should().Equal("10");
        post.Views.Should().Be(250);
        post.ForwardsCount.Should().Be(9);
        post.CommentsCount.Should().Be(4);
        cache.SavedEntries.Should().Contain(entry =>
            entry.Store == CacheConstants.ChannelMessagesStoreName && entry.Id == $"{conversation.Id}:0");
        cache.SavedEntries.Should().ContainSingle(entry =>
                entry.Store == CacheConstants.ChannelCountersMetaStoreName && entry.Id == $"{conversation.Id}")
            .Which.Entry.Should().BeOfType<ChannelCountersManifest>()
            .Which.RefreshedAtUtc.Should().Be(RefreshMoment.UtcDateTime);
    }

    [Fact]
    public async Task RunAsync_ProviderWithoutPostCounters_NoOps()
    {
        // Arrange
        var post = Post("10", DateTime.UtcNow.AddDays(-1), views: 100);
        var provider = new FakeDataProvider { Data = ProviderSets.AllData & ~ProviderData.PostCounters };
        var (appState, conversation, cache) = ChannelState(provider, [post]);
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessageCountersCalls.Should().Be(0);
        post.Views.Should().Be(100);
        cache.SaveCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_NonChannel_NoOps()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var chat = WorkflowTestFactory.Chat("group-1");
        var appState = WorkflowTestFactory.State(provider, new FakeCacheService(), Caching);
        appState.Residency.TryClaimMessageChunks(chat.Id);
        appState.Residency.AppendMessageChunk(chat.Id, new MessageChunk([Post("10", DateTime.UtcNow.AddDays(-1), 100)]));
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = ConversationDescriptor.FromChat(chat) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessageCountersCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_PostsOutsideWindow_AreNotRefreshed()
    {
        // Arrange
        var recent = Post("10", DateTime.UtcNow.AddDays(-1), 100);
        var old = Post("11", DateTime.UtcNow.AddDays(-StatisticsSettings.DefaultCounterRefreshWindowDays - 5), 100);
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, ids, _) => Task.FromResult<IReadOnlyList<DtoMessageCounters>>(
                [.. ids.Select(id => new DtoMessageCounters(id, 999, null, null))]),
        };
        var (appState, conversation, _) = ChannelState(provider, [recent, old]);
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.MessageCounterBatches.SelectMany(batch => batch).Should().Equal("10");
        recent.Views.Should().Be(999);
        old.Views.Should().Be(100);
    }

    [Fact]
    public async Task RunAsync_ServiceMessagesWithoutCounters_AreNotRefreshed()
    {
        // Arrange
        var post = Post("10", DateTime.UtcNow.AddDays(-1), 100);
        var service = new DtoMessage { MessageId = "11", Date = DateTime.UtcNow.AddDays(-1), Views = null };
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, ids, _) => Task.FromResult<IReadOnlyList<DtoMessageCounters>>(
                [.. ids.Select(id => new DtoMessageCounters(id, 5, null, null))]),
        };
        var (appState, conversation, _) = ChannelState(provider, [post, service]);
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.MessageCounterBatches.SelectMany(batch => batch).Should().Equal("10");
    }

    [Fact]
    public async Task RunAsync_MorePostsThanCap_RefreshesOnlyTheNewestCap()
    {
        // Arrange
        var baseDate = DateTime.UtcNow.AddDays(-1);
        var posts = Enumerable.Range(0, StatisticsSettings.MaxCounterRefreshPosts + 1)
            .Select(index => Post(index.ToString(CultureInfo.InvariantCulture), baseDate.AddSeconds(index), 100))
            .ToArray();
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, ids, _) => Task.FromResult<IReadOnlyList<DtoMessageCounters>>(
                [.. ids.Select(id => new DtoMessageCounters(id, 1, null, null))]),
        };
        var (appState, conversation, _) = ChannelState(provider, posts);
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = conversation };

        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Act
        var requested = provider.MessageCounterBatches.SelectMany(batch => batch).ToList();

        // Assert
        requested.Should().HaveCount(StatisticsSettings.MaxCounterRefreshPosts);
        // The oldest post is beyond the newest-first cap, so it is left with its first-download counter.
        requested.Should().NotContain("0");
        posts[0].Views.Should().Be(100);
    }

    [Fact]
    public async Task RunAsync_MaxPostsSetting_CapsTheRefresh()
    {
        // Arrange
        var older = Post("10", DateTime.UtcNow.AddDays(-2), 100);
        var newest = Post("11", DateTime.UtcNow.AddDays(-1), 100);
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, ids, _) => Task.FromResult<IReadOnlyList<DtoMessageCounters>>(
                [.. ids.Select(id => new DtoMessageCounters(id, 500, null, null))]),
        };
        var (appState, conversation, _) = ChannelState(provider, [older, newest]);
        appState.StatisticsSettings = StatisticsSettings.Default with { CounterRefreshMaxPosts = 1 };
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.MessageCounterBatches.SelectMany(batch => batch).Should().Equal("11");
        newest.Views.Should().Be(500);
        older.Views.Should().Be(100);
    }

    [Fact]
    public async Task RunAsync_MaxPostsSettingAboveTheCeiling_AsksForNoMoreThanTheCeiling()
    {
        // Arrange
        var baseDate = DateTime.UtcNow.AddDays(-1);
        var posts = Enumerable.Range(0, StatisticsSettings.MaxCounterRefreshPosts + 1)
            .Select(index => Post(index.ToString(CultureInfo.InvariantCulture), baseDate.AddSeconds(index), 100))
            .ToArray();
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, ids, _) => Task.FromResult<IReadOnlyList<DtoMessageCounters>>(
                [.. ids.Select(id => new DtoMessageCounters(id, 1, null, null))]),
        };
        var (appState, conversation, _) = ChannelState(provider, posts);
        appState.StatisticsSettings = StatisticsSettings.Default with { CounterRefreshMaxPosts = 1000 };
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.MessageCounterBatches.Sum(batch => batch.Count).Should().Be(StatisticsSettings.MaxCounterRefreshPosts);
    }

    [Fact]
    public async Task RunAsync_RefusedPartWay_KeepsTheRefreshedPosts_AndTheDateBeforeIt()
    {
        // Arrange
        var baseDate = DateTime.UtcNow.AddDays(-1);
        var posts = Enumerable.Range(0, ProviderLimits.MessageCountersBatchSize + 1)
            .Select(index => Post(index.ToString(CultureInfo.InvariantCulture), baseDate.AddSeconds(index), 100))
            .ToArray();
        int asked = 0;
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, ids, _) => asked++ == 0
                ? Task.FromResult<IReadOnlyList<DtoMessageCounters>>([.. ids.Select(id => new DtoMessageCounters(id, 250, null, null))])
                : throw new InvalidOperationException("flood"),
        };
        var (appState, conversation, cache) = ChannelState(provider, posts);
        SeedDate(cache, RefreshMoment.UtcDateTime);
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        posts[^1].Views.Should().Be(250);
        posts[0].Views.Should().Be(100, "the oldest post was in the refused batch");
        cache.SavedEntries.Should().Contain(entry => entry.Store == CacheConstants.ChannelMessagesStoreName);
        cache.SavedEntries.Should().NotContain(entry => entry.Store == CacheConstants.ChannelCountersMetaStoreName);
    }

    [Fact]
    public async Task RunAsync_WindowDaysSetting_BoundsTheWindow()
    {
        // Arrange
        var beyondWindow = Post("10", RefreshMoment.UtcDateTime.AddHours(-25), 100);
        var inWindow = Post("11", RefreshMoment.UtcDateTime.AddHours(-23), 100);
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, ids, _) => Task.FromResult<IReadOnlyList<DtoMessageCounters>>(
                [.. ids.Select(id => new DtoMessageCounters(id, 500, null, null))]),
        };
        var (appState, conversation, _) = ChannelState(provider, [beyondWindow, inWindow]);
        appState.StatisticsSettings = StatisticsSettings.Default with { CounterRefreshWindowDays = 1 };
        var step = new RefreshPostCountersStep(new FakeTimeProvider(RefreshMoment)) { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.MessageCounterBatches.SelectMany(batch => batch).Should().Equal("11");
        beyondWindow.Views.Should().Be(100);
    }

    [Fact]
    public async Task RunAsync_ProviderThrows_LoadProceedsWithStaleCounters_AndTheDateBeforeIt()
    {
        // Arrange
        var post = Post("10", DateTime.UtcNow.AddDays(-1), 100);
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, _, _) => throw new InvalidOperationException("flood"),
        };
        var (appState, conversation, cache) = ChannelState(provider, [post]);
        SeedDate(cache, RefreshMoment.UtcDateTime);
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = conversation };

        // Act
        var act = async () => await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        await act.Should().NotThrowAsync();
        post.Views.Should().Be(100);
        cache.SavedEntries.Should().NotContain(entry => entry.Store == CacheConstants.ChannelCountersMetaStoreName);
    }

    [Fact]
    public async Task RunAsync_WithEveryPostOlderThanTheWindow_KeepsTheDateOfTheFirstLoad()
    {
        // Arrange
        var silentSince = RefreshMoment.UtcDateTime.AddDays(-StatisticsSettings.DefaultCounterRefreshWindowDays - 5);
        var provider = new FakeDataProvider();
        var (appState, conversation, cache) = ChannelState(provider, [Post("10", silentSince, 100)]);

        // Act
        await OpenAt(RefreshMoment);
        await OpenAt(RefreshMoment.AddDays(60));

        // Assert
        provider.GetMessageCountersCalls.Should().Be(0);
        DatesOf(cache).Should().Equal(RefreshMoment.UtcDateTime);

        Task OpenAt(DateTimeOffset moment) =>
            new RefreshPostCountersStep(new FakeTimeProvider(moment)) { AppState = appState, Conversation = conversation }
                .RunAsync(new FakeStepExecutionContext(appState));
    }

    [Fact]
    public async Task RunAsync_RefusedOnTheFirstLoadAndTheNext_KeepsTheDateOfTheFirst_UntilARefreshGoesThrough()
    {
        // Arrange
        bool refuses = true;
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, ids, _) => refuses
                ? throw new InvalidOperationException("flood")
                : Task.FromResult<IReadOnlyList<DtoMessageCounters>>([.. ids.Select(id => new DtoMessageCounters(id, 250, null, null))]),
        };
        var (appState, conversation, cache) = ChannelState(provider, [Post("10", RefreshMoment.UtcDateTime.AddDays(-1), 100)]);

        // Act
        await OpenAt(RefreshMoment);
        await OpenAt(RefreshMoment.AddDays(1));
        var afterTwoRefusals = DatesOf(cache);
        refuses = false;
        await OpenAt(RefreshMoment.AddDays(2));

        // Assert
        afterTwoRefusals.Should().Equal(RefreshMoment.UtcDateTime);
        DatesOf(cache).Should().Equal(RefreshMoment.UtcDateTime, RefreshMoment.UtcDateTime.AddDays(2));

        Task OpenAt(DateTimeOffset moment) =>
            new RefreshPostCountersStep(new FakeTimeProvider(moment)) { AppState = appState, Conversation = conversation }
                .RunAsync(new FakeStepExecutionContext(appState));
    }

    [Fact]
    public async Task RunAsync_Cancellation_Propagates()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var post = Post("10", DateTime.UtcNow.AddDays(-1), 100);
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, _, _) =>
            {
                cts.Cancel();
                throw new OperationCanceledException(cts.Token);
            },
        };
        var (appState, conversation, _) = ChannelState(provider, [post]);
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = conversation };

        // Act
        var act = async () => await step.RunAsync(new FakeStepExecutionContext(appState, cts.Token));

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task RunAsync_CachingOff_RefreshesInMemoryWithoutPersisting()
    {
        // Arrange
        var post = Post("10", DateTime.UtcNow.AddDays(-1), 100);
        var provider = new FakeDataProvider
        {
            MessageCountersHandler = (_, _, _) => Task.FromResult<IReadOnlyList<DtoMessageCounters>>(
                [new DtoMessageCounters("10", 250, null, null)]),
        };
        var (appState, conversation, cache) = ChannelState(provider, [post], UserSettings.None);
        var step = new RefreshPostCountersStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        post.Views.Should().Be(250);
        cache.SavedEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task CalculateStatisticsStep_Channel_UsesPersistedRefreshInstantForCountersAsOf()
    {
        // Arrange
        var refreshedAtUtc = new DateTime(2026, 5, 10, 8, 0, 0, DateTimeKind.Utc);
        var cache = new FakeCacheService();
        cache.Seed("channel-1", CacheConstants.ChannelCountersMetaStoreName, new ChannelCountersManifest { RefreshedAtUtc = refreshedAtUtc });
        var channel = WorkflowTestFactory.Channel("channel-1", title: "My Channel");
        var appState = WorkflowTestFactory.State(new FakeDataProvider(), cache, Caching);
        appState.User = WorkflowTestFactory.User("me");
        appState.Channels = [channel];
        var conversation = ConversationDescriptor.FromChannel(channel);
        var step = WorkflowTestFactory.AnalysisStep(appState, conversation, [ChannelPost("p1")]);

        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Act
        var statistics = appState.Residency.GetChannelStatistics(conversation.ResidencyKey);

        // Assert
        statistics.Should().NotBeNull();
        // UserPrincipal is null → UTC display zone, so the "counters as of" instant equals the persisted UTC value.
        statistics!.CountersFetchedAt.Should().Be(refreshedAtUtc);
    }

    private static (ScopedAppState AppState, ConversationDescriptor Conversation, FakeCacheService Cache) ChannelState(
        FakeDataProvider provider, DtoMessage[] messages, UserSettings settings = Caching)
    {
        var cache = new FakeCacheService();
        var channel = WorkflowTestFactory.Channel("channel-1");
        var appState = WorkflowTestFactory.State(provider, cache, settings);
        appState.Channels = [channel];
        var conversation = ConversationDescriptor.FromChannel(channel);
        appState.Residency.TryClaimMessageChunks(conversation.ResidencyKey);
        appState.Residency.AppendMessageChunk(conversation.ResidencyKey, new MessageChunk(messages));
        return (appState, conversation, cache);
    }

    private static void SeedDate(FakeCacheService cache, DateTime refreshedAtUtc) =>
        cache.Seed("channel-1", CacheConstants.ChannelCountersMetaStoreName, new ChannelCountersManifest { RefreshedAtUtc = refreshedAtUtc });

    private static IReadOnlyList<DateTime> DatesOf(FakeCacheService cache) =>
        [.. cache.SavedEntries.Select(saved => saved.Entry).OfType<ChannelCountersManifest>().Select(manifest => manifest.RefreshedAtUtc)];

    private static DtoMessage Post(string id, DateTime dateUtc, int views, int? forwards = null, int? comments = null) => new()
    {
        MessageId = id,
        FromId = "channel-1",
        Date = dateUtc,
        IsPost = true,
        Views = views,
        ForwardsCount = forwards,
        CommentsCount = comments,
    };

    private static Message ChannelPost(string id) => new()
    {
        MessageId = id,
        FromId = "channel-1",
        Date = new DateTime(2026, 5, 1, 9, 0, 0),
        Text = "hello",
        IsPost = true,
    };
}
