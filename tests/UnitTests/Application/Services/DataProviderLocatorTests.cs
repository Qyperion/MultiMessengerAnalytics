using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class DataProviderLocatorTests
{
    [Fact]
    public async Task Locate_ParallelCallsForSameSession_BuildsExactlyOneProvider()
    {
        // Arrange
        const string sessionId = "session-parallel";
        const string providerName = "fake";
        const int concurrency = 10;

        var factory = new CountingFactory(providerName);
        var cacheService = new InMemoryDataProviderCacheService();
        var locator = CreateLocator(cacheService, factory);

        var startGate = new TaskCompletionSource();
        var tasks = Enumerable.Range(0, concurrency)
            .Select(_ => Task.Run(async () =>
            {
                await startGate.Task;
                return await locator.Locate(sessionId, providerName, cancellationToken: TestContext.Current.CancellationToken);
            }))
            .ToArray();

        startGate.SetResult();

        // Act
        var results = await Task.WhenAll(tasks);

        // Assert
        factory.CreateCallCount.Should().Be(1, "the per-session gate must serialize Locate so only one provider is built");
        results.Should().AllSatisfy(p => p.Should().NotBeNull());
        results.Distinct().Should().HaveCount(1, "all callers must receive the same cached instance");
    }

    [Fact]
    public async Task Locate_AfterProviderCached_DropsPerSessionGate()
    {
        // Arrange — a unique session so the assertion is not disturbed by gates other tests leave behind.
        const string sessionId = "session-gate-cleanup";
        var factory = new CountingFactory("fake");
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), factory);

        // Act
        await locator.Locate(sessionId, "fake", cancellationToken: TestContext.Current.CancellationToken);

        // Assert — the one-shot gate is removed once the provider is cached, so Gates does not grow per session.
        GetGates().ContainsKey(sessionId).Should().BeFalse("the per-session gate is dropped after a successful Locate");
    }

    private static ConcurrentDictionary<string, SemaphoreSlim> GetGates() =>
        (ConcurrentDictionary<string, SemaphoreSlim>)typeof(DataProviderLocator)
            .GetField("Gates", BindingFlags.NonPublic | BindingFlags.Static)!
            .GetValue(null)!;

    [Fact]
    public async Task RemoveDataProvider_DisposesUnderlyingProvider()
    {
        // Arrange
        var cacheService = new InMemoryDataProviderCacheService();
        var disposable = new DisposableFakeDataProvider();

        // Act
        cacheService.TrySaveDataProvider(disposable, "session-x");
        cacheService.LoadDataProvider("session-x").Should().BeSameAs(disposable);

        cacheService.RemoveDataProvider("session-x");

        // Assert
        cacheService.LoadDataProvider("session-x").Should().BeNull();
        disposable.DisposedCount.Should().Be(1);
    }

    [Fact]
    public async Task Locate_WhenProviderNameIsUnknown_ThrowsExpectedError()
    {
        // Arrange
        var factory = new CountingFactory("known");
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), factory);

        // Act
        var act = () => locator.Locate("session-unknown", "missing", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("missing provider factory wasn't found!");
        factory.CreateCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Locate_WhenCachedProviderIsUnauthorized_ReturnsCachedProviderWithoutRebuild()
    {
        // Arrange
        const string sessionId = "session-cached-unauthorized";
        var factory = new CountingFactory("fake");
        var cacheService = new InMemoryDataProviderCacheService();
        var cached = new FakeDataProvider { IsAuthorized = false };
        cacheService.TrySaveDataProvider(cached, sessionId);
        var locator = CreateLocator(cacheService, factory);

        // Act
        var result = await locator.Locate(sessionId, "fake", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeSameAs(cached);
        factory.CreateCallCount.Should().Be(0, "current contract trusts the cached provider instance");
    }

    [Fact]
    public async Task Locate_WhenBuiltProviderIsUnauthorized_DisposesItBeforeThrowing()
    {
        // Arrange
        var provider = new DisposableFakeDataProvider { IsAuthorized = false };
        var locator = CreateLocator(
            new InMemoryDataProviderCacheService(),
            new FixedProviderFactory("fake", provider));

        // Act
        var act = () => locator.Locate("session-unauthorized-dispose", "fake", cancellationToken: TestContext.Current.CancellationToken);

        // Assert — the freshly built provider never reaches the cache, so Locate itself must release its client.
        await act.Should().ThrowAsync<SessionCorruptedException>();
        provider.DisposedCount.Should().Be(1);
    }

    [Fact]
    public async Task Locate_WhenTheConnectionFailsWhileTheProviderIsBuilt_PassesItOn_AndBuildsTheProviderOnTheNextTry()
    {
        // Arrange
        const string sessionId = "session-connection-lost";
        var failure = new SocketException((int)SocketError.NetworkUnreachable);
        var factory = new FailingOnceFactory("fake", failure);
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), factory);
        var firstTry = () => locator.Locate(sessionId, "fake", cancellationToken: TestContext.Current.CancellationToken);
        (await firstTry.Should().ThrowAsync<SocketException>()).Which.Should().BeSameAs(failure);

        // Act
        var provider = await locator.Locate(sessionId, "fake", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        provider.IsAuthorized.Should().BeTrue();
        factory.CreateCallCount.Should().Be(2);
    }

    [Fact]
    public async Task Locate_WhenTheHostStopsWhileTheProviderIsBuilt_ReleasesItAndCancels()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var lifetime = new StoppableHostLifetime();
        var cacheService = new DataProviderCacheService(lifetime);
        var factory = new HeldFactory("fake");
        var locator = CreateLocator(cacheService, factory);
        var locating = locator.Locate("session-host-stopping", "fake", cancellationToken: cancellationToken);
        await factory.Building.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        var provider = new DisposableFakeDataProvider();

        // Act
        lifetime.Stop();
        factory.Finish(provider);
        var act = () => locating;

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        provider.DisposedCount.Should().Be(1);
        cacheService.LoadDataProvider("session-host-stopping").Should().BeNull();
    }

    [Fact]
    public async Task Locate_BeforeTheHostStops_KeepsTheProviderUntilTheStopReleasesItOnce()
    {
        // Arrange
        var lifetime = new StoppableHostLifetime();
        var cacheService = new DataProviderCacheService(lifetime);
        var provider = new DisposableFakeDataProvider();
        var locator = CreateLocator(cacheService, new FixedProviderFactory("fake", provider));

        // Act
        var located = await locator.Locate("session-before-stop", "fake", cancellationToken: TestContext.Current.CancellationToken);
        var disposedBeforeStop = provider.DisposedCount;
        lifetime.Stop();
        cacheService.Dispose();

        // Assert
        located.Should().BeSameAs(provider);
        disposedBeforeStop.Should().Be(0);
        provider.DisposedCount.Should().Be(1);
    }

    [Fact]
    public async Task Locate_WithOwnApiCredentials_KeepsThemForTheProviderBuild()
    {
        // Arrange
        var ownPair = new ApiCredentials(2222222, "abcdefabcdefabcdefabcdefabcdefab");
        var factory = new CredentialsReadingFactory("fake");
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), factory, new FakeCacheService());

        // Act
        await locator.Locate("session-own-pair", "fake", shouldBeAuthorized: false, ownPair, TestContext.Current.CancellationToken);

        // Assert
        factory.KeptCredentials.Should().Be(ownPair);
    }

    [Fact]
    public async Task Locate_WithoutOwnApiCredentials_KeepsNone()
    {
        // Arrange
        var factory = new CredentialsReadingFactory("fake");
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), factory, new FakeCacheService());

        // Act
        await locator.Locate("session-app-pair", "fake", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        factory.KeptCredentials.Should().BeNull();
    }

    [Fact]
    public async Task Locate_KeepsProviderAuthUnderTheSessionScopedKey()
    {
        // Arrange
        var store = new FakeCacheService();
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), new AuthWritingFactory("fake"), store);

        // Act
        await locator.Locate("s1", "fake", shouldBeAuthorized: false, cancellationToken: TestContext.Current.CancellationToken);

        // Assert — the same key the session purge deletes by prefix and earlier builds already wrote to disk.
        store.RawKeys.Should().Equal(("sessions:s1:session", "Auth"));
    }

    [Fact]
    public async Task Locate_ProviderOfASessionDeletedSince_WritesItsSignInNoMore()
    {
        // Arrange — the other host deleted the session; this host's provider still writes its sign-in as it closes.
        var store = new FakeCacheService();
        var sessions = InMemorySessionStore.Of("s1");
        var factory = new CacheKeepingFactory("fake");
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), factory, store, sessions);
        await locator.Locate("s1", "fake", shouldBeAuthorized: false, cancellationToken: TestContext.Current.CancellationToken);
        await factory.Cache!.SetAuth("session", [1]);

        // Act
        sessions.Remove("s1");
        await factory.Cache.SetAuth("session", [2]);
        factory.Cache.SetAuthSync("other", [3]);

        // Assert
        store.RawKeys.Should().Equal(("sessions:s1:session", "Auth"));
        (await store.GetRaw("sessions:s1:session", "Auth", TestContext.Current.CancellationToken)).Should().Equal(1);
    }

    [Fact]
    public async Task Locate_ProviderOfASessionDeletedSince_StoresItsDataNoMore()
    {
        // Arrange
        var store = new FakeCacheService();
        var sessions = InMemorySessionStore.Of("s1");
        var factory = new CacheKeepingFactory("fake");
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), factory, store, sessions);
        await locator.Locate("s1", "fake", shouldBeAuthorized: false, cancellationToken: TestContext.Current.CancellationToken);
        var stored = await factory.Cache!.SetData([("page", [1])], TestContext.Current.CancellationToken);

        // Act
        sessions.Remove("s1");
        var storedAfterTheSessionWentAway = await factory.Cache.SetData([("page", [2])], TestContext.Current.CancellationToken);

        // Assert
        stored.Should().BeTrue();
        storedAfterTheSessionWentAway.Should().BeFalse();
        store.RawKeys.Should().Equal(("sessions:s1:page", CacheConstants.ProviderCorpusStoreName));
        (await factory.Cache.GetData("page", TestContext.Current.CancellationToken)).Should().Equal(1);
    }

    [Fact]
    public async Task Locate_TelegramExport_IsFoundByItsProviderNameAndWaitsForAFile()
    {
        // Arrange
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), new TelegramExportProviderFactory(), new FakeCacheService());

        // Act
        var provider = await locator.Locate(
            "session-export", TelegramExportConversationProviderInfo.Name, shouldBeAuthorized: false, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        provider.Should().BeOfType<TelegramExportDataProvider>().Which.IsAuthorized.Should().BeFalse();
        (await provider.GetNextAuthProvider(null, TestContext.Current.CancellationToken)).Should().BeOfType<FileImportAuthProvider>();
    }

    [Fact]
    public async Task Locate_TelegramExport_KeepsItsImportUnderTheSessionKeysOfTheProviderStore_AndFindsItAgain()
    {
        // Arrange
        var store = new FakeCacheService();
        var providers = new InMemoryDataProviderCacheService();
        var locator = CreateLocator(providers, new TelegramExportProviderFactory(), store);
        var provider = await locator.Locate(
            "session-import", TelegramExportConversationProviderInfo.Name, shouldBeAuthorized: false, cancellationToken: TestContext.Current.CancellationToken);
        var export = TelegramExportJson.Full(TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Messages(3)));

        // Act
        await provider.GetNextAuthProvider(
            new FileImportAuthProvider { Content = TelegramExportJson.Stream(export) }, TestContext.Current.CancellationToken);
        providers.RemoveDataProvider("session-import");
        var located = await locator.Locate(
            "session-import", TelegramExportConversationProviderInfo.Name, cancellationToken: TestContext.Current.CancellationToken);

        // Assert — the keys the session purge deletes by prefix.
        store.RawKeys.Select(key => (Regex.Replace(key.Id, ":import:[0-9a-f]{16}:", ":import:T:", RegexOptions.None, TimeSpan.FromSeconds(1)), key.Store)).Should().BeEquivalentTo(
        [
            ("sessions:session-import:meta", CacheConstants.ProviderCorpusStoreName),
            ("sessions:session-import:conversations", CacheConstants.ProviderCorpusStoreName),
            ("sessions:session-import:import:T:page:private:2002:0", CacheConstants.ProviderCorpusStoreName),
        ]);
        located.Should().NotBeSameAs(provider);
        located.IsAuthorized.Should().BeTrue();
    }

    [Fact]
    public async Task Locate_TelegramExportOfASessionWithoutAnImport_CountsAsACorruptedSession()
    {
        // Arrange
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), new TelegramExportProviderFactory(), new FakeCacheService());

        // Act
        var act = () => locator.Locate(
            "session-export-empty", TelegramExportConversationProviderInfo.Name, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<SessionCorruptedException>();
    }

    [Fact]
    public async Task Locate_InstagramExport_IsFoundByItsProviderNameAndWaitsForAFile()
    {
        // Arrange
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), new InstagramProviderFactory(), new FakeCacheService());

        // Act
        var provider = await locator.Locate(
            "session-instagram", InstagramConversationProviderInfo.Name, shouldBeAuthorized: false, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        provider.Should().BeOfType<InstagramDataProvider>().Which.IsAuthorized.Should().BeFalse();
        (await provider.GetNextAuthProvider(null, TestContext.Current.CancellationToken)).Should().BeOfType<FileImportAuthProvider>();
    }

    [Fact]
    public async Task Locate_MessengerExport_IsFoundByItsProviderNameAndWaitsForAFile()
    {
        // Arrange
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), new MessengerProviderFactory(), new FakeCacheService());

        // Act
        var provider = await locator.Locate(
            "session-messenger", MessengerConversationProviderInfo.Name, shouldBeAuthorized: false, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        provider.Should().BeOfType<MessengerDataProvider>().Which.IsAuthorized.Should().BeFalse();
        (await provider.GetNextAuthProvider(null, TestContext.Current.CancellationToken)).Should().BeOfType<FileImportAuthProvider>();
    }

    [Fact]
    public async Task Locate_SignalExport_IsFoundByItsProviderNameAndWaitsForAFile()
    {
        // Arrange
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), new SignalProviderFactory(), new FakeCacheService());

        // Act
        var provider = await locator.Locate(
            "session-signal", SignalConversationProviderInfo.Name, shouldBeAuthorized: false, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        provider.Should().BeOfType<SignalDataProvider>().Which.IsAuthorized.Should().BeFalse();
        (await provider.GetNextAuthProvider(null, TestContext.Current.CancellationToken)).Should().BeOfType<FileImportAuthProvider>();
    }

    [Fact]
    public async Task Locate_WhatsAppExport_IsFoundByItsProviderNameAndWaitsForAFile()
    {
        // Arrange
        var locator = CreateLocator(new InMemoryDataProviderCacheService(), new WhatsAppProviderFactory(), new FakeCacheService());

        // Act
        var provider = await locator.Locate(
            "session-whatsapp", WhatsAppConversationProviderInfo.Name, shouldBeAuthorized: false, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        provider.Should().BeOfType<WhatsAppDataProvider>().Which.IsAuthorized.Should().BeFalse();
        (await provider.GetNextAuthProvider(null, TestContext.Current.CancellationToken)).Should().BeOfType<FileImportAuthProvider>();
    }

    private sealed class CacheKeepingFactory(string providerName) : IDataProviderFactory
    {
        public IConversationProviderCache? Cache { get; private set; }

        public string ProviderName { get; } = providerName;

        public Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default)
        {
            Cache = cache;
            return Task.FromResult<IDataProvider>(new FakeDataProvider());
        }
    }

    private sealed class EverySessionExists : ISessionStore
    {
        public IReadOnlyList<SessionInfo> List() => [];
        public SessionInfo? Get(string sessionId) => new() { SessionId = sessionId };
        public void Upsert(SessionInfo session) { }
        public void Remove(string sessionId) { }
    }

    private sealed class AuthWritingFactory(string providerName) : IDataProviderFactory
    {
        public string ProviderName { get; } = providerName;

        public async Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default)
        {
            await cache.SetAuth("session", [1, 2, 3]);
            return new FakeDataProvider();
        }
    }

    private sealed class CredentialsReadingFactory(string providerName) : IDataProviderFactory
    {
        public ApiCredentials? KeptCredentials { get; private set; }

        public string ProviderName { get; } = providerName;

        public async Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default)
        {
            KeptCredentials = await cache.GetKeptApiCredentials();
            return new FakeDataProvider();
        }
    }

    private sealed class FailingOnceFactory(string providerName, Exception failure) : IDataProviderFactory
    {
        public int CreateCallCount { get; private set; }

        public string ProviderName { get; } = providerName;

        public Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default) =>
            ++CreateCallCount == 1 ? Task.FromException<IDataProvider>(failure) : Task.FromResult<IDataProvider>(new FakeDataProvider());
    }

    private sealed class CountingFactory(string providerName) : IDataProviderFactory
    {
        public int CreateCallCount;

        public string ProviderName { get; } = providerName;

        public async Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref CreateCallCount);
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            return new FakeDataProvider();
        }
    }

    private static DataProviderLocator CreateLocator(
        IDataProviderCacheService cacheService,
        IDataProviderFactory factory,
        ICacheService? store = null,
        ISessionStore? sessions = null)
    {
        var services = new ServiceCollection();
        services.AddScoped<IUserWrapper, UserWrapper>();
        services.AddScoped<ICacheService>(_ => store ?? new FakeCacheService());
        var serviceProvider = services.BuildServiceProvider(validateScopes: true);

        var userWrapper = new UserWrapper
        {
            User = new UserPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Sid, "session-parallel"),
                new Claim(CustomClaimTypes.DecryptionKey, "unit-test-decryption-key"),
            ],
            authenticationType: "UnitTests")),
        };

        return new DataProviderLocator(
            cacheService,
            [factory],
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            userWrapper,
            sessions ?? new EverySessionExists());
    }

    private sealed class InMemoryDataProviderCacheService : IDataProviderCacheService
    {
        private readonly ConcurrentDictionary<string, IDataProvider> _store = new();

        public IDataProvider? LoadDataProvider(string sessionId)
            => _store.TryGetValue(sessionId, out var p) ? p : null;

        public bool TrySaveDataProvider(IDataProvider dataProvider, string sessionId)
        {
            _store[sessionId] = dataProvider;
            return true;
        }

        public void RemoveDataProvider(string sessionId)
        {
            if (_store.TryRemove(sessionId, out var provider) && provider is IDisposable d)
                d.Dispose();
        }
    }

    private sealed class HeldFactory(string providerName) : IDataProviderFactory
    {
        private readonly TaskCompletionSource _building = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<IDataProvider> _built = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string ProviderName { get; } = providerName;

        public Task Building => _building.Task;

        public void Finish(IDataProvider provider) => _built.SetResult(provider);

        public Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default)
        {
            _building.TrySetResult();
            return _built.Task;
        }
    }

    private sealed class FixedProviderFactory(string providerName, IDataProvider provider) : IDataProviderFactory
    {
        public string ProviderName { get; } = providerName;

        public Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default)
            => Task.FromResult(provider);
    }
}
