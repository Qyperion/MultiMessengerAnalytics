using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.SessionManagerFixture;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class SessionJoinTests
{
    [Fact]
    public async Task FinalizeLogin_RepeatSignInOfAnAccount_JoinsItsEarlierSessionWithItsDataAndChoices()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "42");
        var signingIn = SigningIn("new");
        await cache.Of(earlier).SaveRaw(SignInRow, [1, 1], CacheConstants.AuthStoreName, cancellationToken);
        await cache.Of(earlier).Save("chunk-0", 42, CacheConstants.MessagesStoreName, cancellationToken);
        await cache.Of(signingIn).SaveRaw(SignInRow, [9, 9, 9], CacheConstants.AuthStoreName, cancellationToken);
        await cache.Of(signingIn).SaveRaw("apiCredentials", [7], CacheConstants.AuthStoreName, cancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var dataProviderCache = new RecordingDataProviderCache();
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, dataProviderCache, userWrapper);

        // Act
        await manager.FinalizeLogin("new", Account("42", "Арина", "Тополя"), TimeZoneInfo.Utc);

        // Assert
        userWrapper.User!.SessionId.Should().Be("earlier");
        sessionStore.Get("new").Should().BeNull();
        var joined = sessionStore.Get("earlier")!;
        joined.AccountName.Should().Be("Арина Тополя");
        joined.AccountId.Should().Be("42");
        joined.AwaitsFirstSetup.Should().BeFalse();
        joined.Preferences.Should().ContainKey(CustomClaimTypes.UserSettings).WhoseValue.Should().Be("4");
        (await cache.Of(earlier).GetRaw(SignInRow, CacheConstants.AuthStoreName, cancellationToken)).Should().Equal(9, 9, 9);
        (await cache.Of(earlier).GetRaw("apiCredentials", CacheConstants.AuthStoreName, cancellationToken)).Should().Equal(7);
        (await cache.Of(earlier).TryGet("chunk-0", CacheConstants.MessagesStoreName, cancellationToken)).Should().Be((true, 42));
        (await cache.Of(signingIn).GetEntrySizes("", CacheConstants.AuthStoreName, cancellationToken)).Should().BeEmpty();
        dataProviderCache.RemovedSessionIds.Should().Contain(["new", "earlier"]);
    }

    [Fact]
    public async Task FinalizeLogin_OfAnAccountWhoseKeyIsLost_BringsItsSessionBackWithANewKeyAndItsChoices()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "42");
        await cache.Of(earlier).SaveRaw(SignInRow, [1, 1], CacheConstants.AuthStoreName, cancellationToken);
        await cache.Of(earlier).Save("chunk-0", 42, CacheConstants.MessagesStoreName, cancellationToken);
        earlier.DecryptionKey = "as-stored";
        earlier.IsKeyLost = true;
        var signingIn = SigningIn("new");
        await cache.Of(signingIn).SaveRaw(SignInRow, [9, 9, 9], CacheConstants.AuthStoreName, cancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper);

        // Act
        await manager.FinalizeLogin("new", Account("42", "Арина", "Тополя"), TimeZoneInfo.Utc);

        // Assert
        userWrapper.User!.SessionId.Should().Be("earlier");
        var joined = sessionStore.List().Should().ContainSingle().Subject;
        joined.IsKeyLost.Should().BeFalse();
        joined.DecryptionKey.Should().NotBe("as-stored");
        joined.Preferences.Should().ContainKey(CustomClaimTypes.UserSettings).WhoseValue.Should().Be("4");
        (await cache.Of(joined).GetRaw(SignInRow, CacheConstants.AuthStoreName, cancellationToken)).Should().Equal(9, 9, 9);
        (await cache.Of(joined).GetEntrySizes("", CacheConstants.MessagesStoreName, cancellationToken)).Should().BeEmpty();
    }

    [Fact]
    public async Task FinalizeLogin_AnotherAccountWithTheSameNameAndNumber_GetsASessionOfItsOwn()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "41");
        var signingIn = SigningIn("new");
        await cache.Of(earlier).SaveRaw(SignInRow, [1], CacheConstants.AuthStoreName, cancellationToken);
        await cache.Of(signingIn).SaveRaw(SignInRow, [9], CacheConstants.AuthStoreName, cancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper);

        // Act
        await manager.FinalizeLogin("new", Account("42", "Остап"), TimeZoneInfo.Utc);

        // Assert
        userWrapper.User!.SessionId.Should().Be("new");
        sessionStore.Get("new")!.AwaitsFirstSetup.Should().BeTrue();
        sessionStore.Get("earlier")!.AccountId.Should().Be("41");
        (await cache.Of(earlier).GetRaw(SignInRow, CacheConstants.AuthStoreName, cancellationToken)).Should().Equal(1);
    }

    [Fact]
    public async Task FinalizeLogin_AnotherProvidersSessionOfTheSameNumber_IsNotJoined()
    {
        // Arrange
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "42");
        earlier.ProviderName = "Signal export";
        var signingIn = SigningIn("new");
        await cache.Of(signingIn).SaveRaw(SignInRow, [9], CacheConstants.AuthStoreName, TestContext.Current.CancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper);

        // Act
        await manager.FinalizeLogin("new", Account("42", "Остап"), TimeZoneInfo.Utc);

        // Assert
        userWrapper.User!.SessionId.Should().Be("new");
        sessionStore.List().Should().HaveCount(2);
    }

    [Fact]
    public async Task FinalizeLogin_AnotherSignInOfTheAccountStillWaitingForItsCode_IsNotJoined()
    {
        // Arrange
        using var cache = new EncryptedSessionCache();
        var waiting = EarlierSession("waiting", accountId: "42");
        waiting.IsPending = true;
        var signingIn = SigningIn("new");
        await cache.Of(signingIn).SaveRaw(SignInRow, [9], CacheConstants.AuthStoreName, TestContext.Current.CancellationToken);
        var sessionStore = new InMemorySessionStore(waiting, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper);

        // Act
        await manager.FinalizeLogin("new", Account("42", "Остап"), TimeZoneInfo.Utc);

        // Assert
        userWrapper.User!.SessionId.Should().Be("new");
        sessionStore.Get("waiting").Should().NotBeNull();
    }

    [Fact]
    public async Task FinalizeLogin_AccountWithSeveralEarlierSessions_JoinsTheMostRecentlyUsed()
    {
        // Arrange
        using var cache = new EncryptedSessionCache();
        var older = EarlierSession("older", accountId: "42", lastUsedAt: new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc));
        var recent = EarlierSession("recent", accountId: "42", lastUsedAt: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc));
        var signingIn = SigningIn("new");
        await cache.Of(signingIn).SaveRaw(SignInRow, [9], CacheConstants.AuthStoreName, TestContext.Current.CancellationToken);
        var sessionStore = new InMemorySessionStore(older, recent, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper);

        // Act
        await manager.FinalizeLogin("new", Account("42", "Остап"), TimeZoneInfo.Utc);

        // Assert
        userWrapper.User!.SessionId.Should().Be("recent");
        sessionStore.List().Select(session => session.SessionId).Should().BeEquivalentTo("older", "recent");
    }

    [Fact]
    public async Task FinalizeLogin_WhenTheSignInCannotBeMoved_KeepsTheEarlierSessionAndFinishesTheNewOne()
    {
        // Arrange — the new session has no sign-in rows to move.
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "42");
        var signingIn = SigningIn("new");
        await cache.Of(earlier).SaveRaw(SignInRow, [1], CacheConstants.AuthStoreName, TestContext.Current.CancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper);

        // Act
        await manager.FinalizeLogin("new", Account("42", "Остап"), TimeZoneInfo.Utc);

        // Assert
        userWrapper.User!.SessionId.Should().Be("new");
        sessionStore.Get("new")!.IsPending.Should().BeFalse();
        (await cache.Of(earlier).GetRaw(SignInRow, CacheConstants.AuthStoreName, TestContext.Current.CancellationToken)).Should().Equal(1);
    }

    [Fact]
    public async Task FinalizeLogin_WhenTheMovedSignInCannotBeSaved_LeavesTheEarlierSignInWhole()
    {
        // Arrange — of the two rows moving into the earlier session, the second cannot be encrypted.
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "42");
        var signingIn = SigningIn("new");
        await cache.Of(earlier).SaveRaw(SignInRow, [1, 1], CacheConstants.AuthStoreName, cancellationToken);
        await cache.Of(earlier).SaveRaw("apiCredentials", [2], CacheConstants.AuthStoreName, cancellationToken);
        await cache.Of(signingIn).SaveRaw(SignInRow, [9, 9, 9], CacheConstants.AuthStoreName, cancellationToken);
        await cache.Of(signingIn).SaveRaw("apiCredentials", [7], CacheConstants.AuthStoreName, cancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper);
        cache.FailTheEncryptionAfter(successfulOnes: 1);

        // Act
        await manager.FinalizeLogin("new", Account("42", "Остап"), TimeZoneInfo.Utc);

        // Assert
        (await cache.Of(earlier).GetIds("", CacheConstants.AuthStoreName, cancellationToken)).Should().BeEquivalentTo(SignInRow, "apiCredentials");
        (await cache.Of(earlier).GetRaw(SignInRow, CacheConstants.AuthStoreName, cancellationToken)).Should().Equal(1, 1);
        (await cache.Of(earlier).GetRaw("apiCredentials", CacheConstants.AuthStoreName, cancellationToken)).Should().Equal(2);
        (await cache.Of(signingIn).GetRaw(SignInRow, CacheConstants.AuthStoreName, cancellationToken)).Should().Equal(9, 9, 9);
        (await cache.Of(signingIn).GetRaw("apiCredentials", CacheConstants.AuthStoreName, cancellationToken)).Should().Equal(7);
        userWrapper.User!.SessionId.Should().Be("new");
        sessionStore.List().Select(session => session.SessionId).Should().BeEquivalentTo("earlier", "new");
        sessionStore.Get("new")!.AwaitsFirstSetup.Should().BeTrue();
    }

    private const string SignInRow = "telegramSession:wtelegram";
}
