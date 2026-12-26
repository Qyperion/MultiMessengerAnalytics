using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Settings;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

internal sealed class EncryptedSessionCache : IDisposable
{
    private readonly TemporaryLiteDatabase _database = TemporaryLiteDatabase.Create();
    private readonly ServiceProvider _services;

    public EncryptedSessionCache()
    {
        var database = _database.Open();
        var keyCache = new AesKeyCache();
        var services = new ServiceCollection();
        services.AddScoped<IUserWrapper, UserWrapper>();
        services.AddScoped<ICacheService>(provider => TestCaches.Open(
            database,
            new FailingOnceEncryption(new AesEncryptionService(provider.GetRequiredService<IUserWrapper>(), keyCache), this)));
        _services = services.BuildServiceProvider(validateScopes: true);
    }

    private int _encryptionsBeforeTheFailure = int.MaxValue;

    public void FailTheEncryptionAfter(int successfulOnes) => _encryptionsBeforeTheFailure = successfulOnes;

    private sealed class FailingOnceEncryption(IEncryptionService inner, EncryptedSessionCache owner) : IEncryptionService
    {
        public byte[] Encrypt(byte[] plainBytes)
        {
            if (Interlocked.Decrement(ref owner._encryptionsBeforeTheFailure) == -1)
                throw new InvalidOperationException("The row cannot be encrypted.");

            return inner.Encrypt(plainBytes);
        }

        public byte[] Decrypt(byte[] encryptedBytes) => inner.Decrypt(encryptedBytes);
    }

    public ICacheService Of(SessionInfo session)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Sid, session.SessionId),
                new Claim(CustomClaimTypes.DecryptionKey, session.DecryptionKey),
            ],
            "UnitTests");
        return SessionScopedCacheService.Create(_services.GetRequiredService<IServiceScopeFactory>(), new UserPrincipal(identity), session.SessionId);
    }

    public SessionManager ManagerOver(
        ISessionStore sessionStore,
        IDataProviderCacheService dataProviderCache,
        IUserWrapper userWrapper,
        IReadOnlyCollection<IDataProviderFactory>? providerFactories = null) => new(
        sessionStore,
        dataProviderCache,
        _services.GetRequiredService<IServiceScopeFactory>(),
        new FakeJwtService(),
        new JwtSettings { Version = 1 },
        userWrapper,
        providerFactories ?? [],
        new RecordingSessionDiagnostics());

    public IConversationProviderCache ProviderCacheOf(SessionInfo session) => new ConversationProviderCache(Of(session));

    public void Dispose()
    {
        _services.Dispose();
        _database.Dispose();
    }
}
