using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using System.Collections.Concurrent;

namespace MultiMessengerAnalytics.Application.Services;

public class DataProviderLocator : IDataProviderLocator
{
    // Serializes Locate() per session so one session never gets two providers; dropped once the provider is cached.
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new();

    private readonly IDataProviderCacheService _dataProviderCacheService;
    private readonly IReadOnlyDictionary<string, IDataProviderFactory> _factories;
    private readonly IServiceScopeFactory _cacheScopeFactory;
    private readonly IUserWrapper _userWrapper;
    private readonly ISessionStore _sessionStore;

    public DataProviderLocator(
        IDataProviderCacheService dataProviderCacheService,
        IReadOnlyCollection<IDataProviderFactory> factories,
        IServiceScopeFactory cacheScopeFactory,
        IUserWrapper userWrapper,
        ISessionStore sessionStore)
    {
        _dataProviderCacheService = dataProviderCacheService;
        _cacheScopeFactory = cacheScopeFactory;
        _userWrapper = userWrapper;
        _sessionStore = sessionStore;
        _factories = factories.GroupBy(x => x.ProviderName)
            .ToDictionary(x => x.Key, x => x.First());
    }

    public async Task<IDataProvider> Locate(
        string sessionId,
        string providerName,
        bool shouldBeAuthorized = true,
        ApiCredentials? ownApiCredentials = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(providerName))
            throw new InvalidOperationException("User has no active provider!");

        if (!_factories.TryGetValue(providerName, out var factory))
            throw new InvalidOperationException($"{providerName} provider factory wasn't found!");

        var loadedService = _dataProviderCacheService.LoadDataProvider(sessionId);
        if (loadedService is not null)
            return loadedService;

        var gate = Gates.GetOrAdd(sessionId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            loadedService = _dataProviderCacheService.LoadDataProvider(sessionId);
            if (loadedService is not null)
                return loadedService;

            var cache = new SessionBoundProviderCache(
                new ConversationProviderCache(
                    SessionScopedCacheService.Create(_cacheScopeFactory, _userWrapper.User, sessionId)),
                _sessionStore,
                sessionId);
            if (ownApiCredentials is not null)
                await cache.KeepApiCredentials(ownApiCredentials).ConfigureAwait(false);

            var provider = await factory.Create(sessionId, cache, cancellationToken).ConfigureAwait(false);
            if (provider is null)
                throw new InvalidOperationException($"Provider {providerName} has broken factory!");

            if (shouldBeAuthorized && !provider.IsAuthorized)
            {
                // The provider never reaches the cache, so nothing else can release its connected client.
                DataProviderCacheService.TryDispose(provider, "Failed to dispose unauthorized IDataProvider");
                throw new SessionCorruptedException();
            }

            if (!_dataProviderCacheService.TrySaveDataProvider(provider, sessionId))
            {
                DataProviderCacheService.TryDispose(provider, "Failed to dispose an IDataProvider built while the host stopped");
                throw new OperationCanceledException("The host stopped while the data provider was being built.");
            }

            // Waiters and late arrivals on a fresh gate both re-check the cache: at worst two gates, never two
            // providers. Not disposed: a waiter may still hold it.
            Gates.TryRemove(sessionId, out _);

            return provider;
        }
        finally
        {
            gate.Release();
        }
    }
}
