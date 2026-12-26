using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Settings;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.SessionManagerFixture;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class SessionManagerTests
{
    private static readonly DateTime SignInMoment = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task DeleteSession_PurgesEveryCacheStoreForThatSession()
    {
        // The session's AES key dies with it, so every store must be swept — leftover rows would be undecryptable garbage.

        // Arrange
        var cache = new FakeCacheService();
        var services = new ServiceCollection();
        services.AddScoped<IUserWrapper, UserWrapper>();
        services.AddSingleton<ICacheService>(cache);
        var provider = services.BuildServiceProvider(validateScopes: true);

        var sessionStore = new RecordingSessionStore(Session("s1", "Остап", DateTime.UtcNow));
        var dataProviderCache = new RecordingDataProviderCache();
        var diagnostics = new RecordingSessionDiagnostics();
        var manager = new SessionManager(
            sessionStore,
            dataProviderCache,
            provider.GetRequiredService<IServiceScopeFactory>(),
            jwtService: null!,
            jwtSettings: null!,
            userWrapper: new UserWrapper(),
            providerFactories: [],
            diagnostics);

        // Act
        await manager.DeleteSession("s1");

        // Assert
        diagnostics.ClearedSessions.Should().Equal("s1");
        cache.DeleteByPrefixStores.Should().BeEquivalentTo(CacheConstants.AllStoreNames);
        dataProviderCache.RemovedSessionIds.Should().Equal("s1");
        sessionStore.RemovedSessionIds.Should().Equal("s1");
    }

    [Fact]
    public async Task DeleteSession_OfASignInThatNeverEnded_KeepsItsCallsInTheLog()
    {
        // Arrange
        var sessionStore = new RecordingSessionStore(new SessionInfo { SessionId = "s1", ProviderName = "Telegram", IsPending = true });
        var diagnostics = new RecordingSessionDiagnostics();
        var manager = PurgingManagerOver(sessionStore, new RecordingDataProviderCache(), new FakeCacheService(), diagnostics);

        // Act
        await manager.DeleteSession("s1");

        // Assert
        sessionStore.RemovedSessionIds.Should().Equal("s1");
        diagnostics.ClearedSessions.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Telegram")]
    [InlineData("WhatsApp export")]
    public async Task CreatePendingSession_KeepsAnotherSignInStartedMinutesAgo(string otherProvider)
    {
        // Every tab and both hosts share the session store: another page may still be waiting for its code.

        // Arrange
        var sessionStore = new RecordingSessionStore(new SessionInfo
        {
            SessionId = "other",
            ProviderName = otherProvider,
            IsPending = true,
            CreatedAt = SignInMoment - TimeSpan.FromMinutes(5),
        });
        var dataProviderCache = new RecordingDataProviderCache();
        var cache = new FakeCacheService();
        var manager = PurgingManagerOver(sessionStore, dataProviderCache, cache);

        // Act
        await manager.CreatePendingSession("Telegram");

        // Assert
        sessionStore.RemovedSessionIds.Should().BeEmpty();
        dataProviderCache.RemovedSessionIds.Should().BeEmpty();
        cache.DeleteByPrefixStores.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Telegram")]
    [InlineData("WhatsApp export")]
    public async Task CreatePendingSession_DeletesAnAbandonedSignIn_WithItsProviderAndCacheRows(string abandonedProvider)
    {
        // Arrange
        var sessionStore = new RecordingSessionStore(new SessionInfo
        {
            SessionId = "stale",
            ProviderName = abandonedProvider,
            IsPending = true,
            CreatedAt = SignInMoment - SessionManager.AbandonedSignInAge - TimeSpan.FromMinutes(1),
        });
        var dataProviderCache = new RecordingDataProviderCache();
        var cache = new FakeCacheService();
        var manager = PurgingManagerOver(sessionStore, dataProviderCache, cache);

        // Act
        await manager.CreatePendingSession("Telegram");

        // Assert
        cache.DeleteByPrefixStores.Should().BeEquivalentTo(CacheConstants.AllStoreNames);
        dataProviderCache.RemovedSessionIds.Should().Equal("stale");
        sessionStore.RemovedSessionIds.Should().Equal("stale");
    }

    [Fact]
    public async Task CreatePendingSession_ReadsAStoredLocalTimeAsTheSameMoment()
    {
        // LiteDB hands CreatedAt back in local time; east of UTC an hour-old sign-in would otherwise look young.

        // Arrange
        var sessionStore = new RecordingSessionStore(new SessionInfo
        {
            SessionId = "stale",
            ProviderName = "Telegram",
            IsPending = true,
            CreatedAt = (SignInMoment - SessionManager.AbandonedSignInAge - TimeSpan.FromMinutes(1)).ToLocalTime(),
        });
        var manager = PurgingManagerOver(sessionStore, new RecordingDataProviderCache(), new FakeCacheService());

        // Act
        await manager.CreatePendingSession("Telegram");

        // Assert
        sessionStore.RemovedSessionIds.Should().Equal("stale");
    }

    [Fact]
    public async Task ActivateSession_RestoresTheSavedPreferences_InsteadOfTheDefaults()
    {
        // Arrange
        var kyiv = TestTimeZones.Kyiv;
        var session = Session("s1", "Остап", DateTime.UtcNow);
        session.Preferences = new Dictionary<string, string>
        {
            [CustomClaimTypes.UserSettings] =
                (UserSettings.FetchReactionIdentities | UserSettings.ShowLoadingExtras).ToClaimValue(),
            [CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(kyiv),
            [CustomClaimTypes.ZonePeriods] = "2019-09-01..2021-06-30=UTC",
            [CustomClaimTypes.RegionalFormat] = "uk-UA",
            [CustomClaimTypes.StatisticsSettings] = "{\"DayStartHour\":6}",
        };
        var userWrapper = new UserWrapper();
        var manager = ManagerOver(new RecordingSessionStore(session), userWrapper);

        // Act
        await manager.ActivateSession("s1", TimeZoneInfo.Utc);

        // Assert
        var principal = userWrapper.User!;
        principal.Settings.Should().Be(UserSettings.FetchReactionIdentities | UserSettings.ShowLoadingExtras);
        principal.Timezone!.Id.Should().Be(kyiv.Id);
        principal.ZoneTimeline!.Periods.Should().Equal(new ZonePeriod(new DateOnly(2019, 9, 1), new DateOnly(2021, 6, 30), TimeZoneInfo.Utc));
        principal.RegionalFormatCulture!.Name.Should().Be("uk-UA");
        principal.StatisticsSettingsJson.Should().Be("{\"DayStartHour\":6}");
        principal.SessionId.Should().Be("s1");
    }

    [Fact]
    public async Task ActivateSession_WithoutSavedPreferences_StartsInTheBrowserZoneWithTheDefaultSwitches()
    {
        // Arrange
        var userWrapper = new UserWrapper();
        var manager = ManagerOver(new RecordingSessionStore(Session("s1", "Остап", DateTime.UtcNow)), userWrapper);

        // Act
        await manager.ActivateSession("s1", TimeZoneInfo.Utc);

        // Assert
        var principal = userWrapper.User!;
        principal.Settings.Should().Be(UserSettings.Default);
        principal.Timezone.Should().Be(TimeZoneInfo.Utc);
        principal.FindFirst(CustomClaimTypes.Timezone)!.Value.Should().Be(TimeZoneInfo.Utc.Id);
        principal.RegionalFormatCulture.Should().BeNull();
        principal.StatisticsSettingsJson.Should().BeNull();
    }

    [Fact]
    public async Task ActivateSession_WhoseKeyIsLost_SignsNoOneIn()
    {
        // Arrange
        var session = Session("s1", "Остап", DateTime.UtcNow);
        session.IsKeyLost = true;
        var userWrapper = new UserWrapper();
        var manager = ManagerOver(new RecordingSessionStore(session), userWrapper);

        // Act
        var act = () => manager.ActivateSession("s1", TimeZoneInfo.Utc);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        userWrapper.User.Should().BeNull();
    }

    [Fact]
    public async Task FinalizeLogin_LeavesTheNewSessionAwaitingTheFirstSetup()
    {
        // Arrange
        var sessionStore = new RecordingSessionStore(Session("s1", string.Empty, DateTime.UtcNow, isPending: true));
        var manager = ManagerOver(sessionStore, new UserWrapper());

        // Act
        await manager.FinalizeLogin("s1", new DtoUser { Id = "1", FirstName = "Остап", Phone = "380000000000" }, TimeZoneInfo.Utc);

        // Assert
        manager.GetSession("s1")!.AwaitsFirstSetup.Should().BeTrue();
    }

    [Theory]
    [InlineData(" Остап ", "  Тестовий", "Остап Тестовий")]
    [InlineData("Остап", "   ", "Остап")]
    [InlineData("  ", "", "380000000000")]
    public async Task FinalizeLogin_NamesTheAccountByTheTrimmedName_OrByThePhoneWithoutOne(string firstName, string lastName, string expected)
    {
        // Arrange
        var sessionStore = new RecordingSessionStore(Session("s1", string.Empty, DateTime.UtcNow, isPending: true));
        var manager = ManagerOver(sessionStore, new UserWrapper());

        // Act
        await manager.FinalizeLogin("s1", new DtoUser { Id = "1", FirstName = firstName, LastName = lastName, Phone = "380000000000" }, TimeZoneInfo.Utc);

        // Assert
        manager.GetSession("s1")!.AccountName.Should().Be(expected);
    }

    [Fact]
    public async Task FinalizeLogin_OfAnImportedSnapshot_KeepsWhereItsDataEnds()
    {
        // Arrange
        using var cache = new EncryptedSessionCache();
        var signingIn = SigningIn("new");
        var sessionStore = new InMemorySessionStore(signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper());
        var newestMessage = new DateTime(2026, 11, 16, 9, 30, 0, DateTimeKind.Utc);

        // Act
        await manager.FinalizeLogin("new", Account("42", "Остап"), TimeZoneInfo.Utc, newestMessage);

        // Assert
        sessionStore.Get("new")!.DataEndsAt.Should().Be(newestMessage);
    }

    [Fact]
    public void CompleteFirstSetup_ClearsTheFlag()
    {
        // Arrange
        var session = Session("s1", "Остап", DateTime.UtcNow);
        session.AwaitsFirstSetup = true;
        var manager = ManagerOver(new RecordingSessionStore(session), new UserWrapper());

        // Act
        manager.CompleteFirstSetup("s1");

        // Assert
        manager.GetSession("s1")!.AwaitsFirstSetup.Should().BeFalse();
    }

    [Fact]
    public void SavePreferences_KeepsOnlyThePreferenceClaims()
    {
        // Arrange
        var manager = ManagerOver(new RecordingSessionStore(Session("s1", "Остап", DateTime.UtcNow)), new UserWrapper());

        // Act
        manager.SavePreferences("s1",
        [
            new Claim(ClaimTypes.Sid, "s1"),
            new Claim(CustomClaimTypes.DecryptionKey, "key"),
            new Claim(CustomClaimTypes.UserSettings, "4"),
            new Claim(CustomClaimTypes.Timezone, "zone"),
            new Claim(CustomClaimTypes.ZonePeriods, "periods"),
        ]);

        // Assert
        manager.GetSession("s1")!.Preferences.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            [CustomClaimTypes.UserSettings] = "4",
            [CustomClaimTypes.Timezone] = "zone",
            [CustomClaimTypes.ZonePeriods] = "periods",
        });
    }

    [Fact]
    public void SaveImport_KeepsTheNewDateAndName_AndANumberOnlyWhenTheOwnerHasOne()
    {
        // Arrange
        var manager = ManagerOver(new RecordingSessionStore(Session("s1", "Остап", DateTime.UtcNow)), new UserWrapper());
        var dataEnds = new DateTime(2026, 11, 17, 9, 0, 0, DateTimeKind.Utc);

        // Act
        manager.SaveImport("s1", new DtoUser { Id = "1", FirstName = "Остап", LastName = "Тестовий" }, dataEnds);

        // Assert
        manager.GetSession("s1").Should().BeEquivalentTo(
            new { AccountName = "Остап Тестовий", Phone = "380000000000", DataEndsAt = (DateTime?)dataEnds },
            options => options.ExcludingMissingMembers());
    }

    [Fact]
    public void SaveImport_ASessionNoFileHadToldTheOwnerOf_TakesTheAccountOfTheFirstThatDoes()
    {
        // Arrange
        var manager = ManagerOver(new RecordingSessionStore(Session("s1", "WhatsApp export", DateTime.UtcNow, provider: "WhatsApp export")), new UserWrapper());

        // Act
        manager.SaveImport("s1", new DtoUser { Id = string.Empty, FirstName = "WhatsApp export" }, dataEndsAtUtc: null);
        var stillNone = manager.GetSession("s1")!.AccountId;
        manager.SaveImport("s1", new DtoUser { Id = "olena", FirstName = "Olena" }, dataEndsAtUtc: null);

        // Assert
        stillNone.Should().BeNull();
        manager.GetSession("s1").Should().BeEquivalentTo(new { AccountId = "olena", AccountName = "Olena" }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public void SaveImport_KeepsTheAccountOfASessionThatHasOne()
    {
        // Arrange
        var session = Session("s1", "You", DateTime.UtcNow, provider: "WhatsApp export");
        session.AccountId = "web-account";
        var manager = ManagerOver(new RecordingSessionStore(session), new UserWrapper());

        // Act
        manager.SaveImport("s1", new DtoUser { Id = "web-account", FirstName = "Olena" }, dataEndsAtUtc: null);
        manager.SaveImport("s1", new DtoUser { Id = "other", FirstName = "Olena" }, dataEndsAtUtc: null);

        // Assert
        manager.GetSession("s1")!.AccountId.Should().Be("web-account");
    }

    private static SessionManager ManagerOver(ISessionStore sessionStore, IUserWrapper userWrapper) => new(
        sessionStore,
        new RecordingDataProviderCache(),
        cacheScopeFactory: null!,
        new FakeJwtService(),
        new JwtSettings { Version = 1 },
        userWrapper,
        providerFactories: [],
        new RecordingSessionDiagnostics());

    private static SessionManager PurgingManagerOver(
        ISessionStore sessionStore,
        IDataProviderCacheService dataProviderCache,
        ICacheService cache,
        ISessionDiagnostics? diagnostics = null)
    {
        var services = new ServiceCollection();
        services.AddScoped<IUserWrapper, UserWrapper>();
        services.AddSingleton(cache);
        var provider = services.BuildServiceProvider(validateScopes: true);

        return new SessionManager(
            sessionStore,
            dataProviderCache,
            provider.GetRequiredService<IServiceScopeFactory>(),
            new FakeJwtService(),
            new JwtSettings { Version = 1 },
            new UserWrapper(),
            providerFactories: [],
            diagnostics ?? new RecordingSessionDiagnostics(),
            new FakeTimeProvider(new DateTimeOffset(SignInMoment)));
    }

    private sealed class RecordingSessionStore(SessionInfo session) : ISessionStore
    {
        private SessionInfo _session = session;
        public List<string> RemovedSessionIds { get; } = [];

        public IReadOnlyList<SessionInfo> List() => _session is null ? [] : [_session];
        public SessionInfo? Get(string sessionId) => _session?.SessionId == sessionId ? _session : null;
        public void Upsert(SessionInfo session) => _session = session;
        public void Remove(string sessionId)
        {
            RemovedSessionIds.Add(sessionId);
            _session = null!;
        }
    }
}
