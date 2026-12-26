using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Net.Sockets;

using TL;

using WTelegram;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram;

public class WTelegramProviderFactoryTests
{
    private static readonly ApiCredentials AppPair = new(111111, "00000000000000000000000000000000");
    private static readonly ApiCredentials OwnPair = new(2222222, "abcdefabcdefabcdefabcdefabcdefab");

    private const long AccountId = 42;

    [Fact]
    public async Task CredentialsFor_SessionWithoutItsOwnPair_UsesTheAppPair()
    {
        // Arrange
        var factory = CreateFactory();

        // Act
        var credentials = await factory.CredentialsFor(new RecordingConversationProviderCache());

        // Assert
        credentials.Should().Be(AppPair);
    }

    [Fact]
    public async Task CredentialsFor_SessionThatSignedInWithItsOwnPair_KeepsUsingIt()
    {
        // Arrange
        var factory = CreateFactory();
        var cache = new RecordingConversationProviderCache();
        await cache.KeepApiCredentials(OwnPair);

        // Act
        var credentials = await factory.CredentialsFor(cache);

        // Assert
        credentials.Should().Be(OwnPair);
    }

    [Fact]
    public async Task Create_WithUnknownRateLimitingMode_ReportsTheSettingsArgument()
    {
        const RateLimitingMode unknownMode = (RateLimitingMode)int.MaxValue;
        var factory = new WTelegramProviderFactory(
            new TelegramApiSettings
            {
                ApiId = AppPair.ApiId,
                ApiHash = AppPair.ApiHash,
                RateLimiting = new RateLimitingSettings { Mode = unknownMode },
            },
            new RecordingApiCallRecorder());

        var act = () => factory.Create("session-1", new RecordingConversationProviderCache(), TestContext.Current.CancellationToken);

        var exception = (await act.Should().ThrowAsync<ArgumentOutOfRangeException>()).Which;
        exception.ParamName.Should().Be("settings");
        exception.ActualValue.Should().Be(unknownMode);
    }

    [Theory]
    [InlineData(RateLimitingMode.None)]
    [InlineData(RateLimitingMode.Reactive)]
    [InlineData(RateLimitingMode.Proactive)]
    public async Task Create_ForANewSession_GivesAProviderNobodyIsSignedInWith(RateLimitingMode mode)
    {
        // Arrange
        var factory = CreateFactory(mode);

        // Act
        using var provider = (IDisposable)await factory.Create("session-1", new RecordingConversationProviderCache(), TestContext.Current.CancellationToken);

        // Assert
        ((IDataProvider)provider).IsAuthorized.Should().BeFalse();
    }

    [Fact]
    public async Task Create_WhenTheStoredSessionCannotBeRead_StartsOverWithAnEmptyOne()
    {
        // Arrange
        byte[] unreadable = [.. Enumerable.Repeat((byte)0xAB, 256)];
        var cache = new RecordingConversationProviderCache();
        await cache.SetAuth(WTelegramSessionStore.SessionCacheKey, unreadable);

        // Act
        using var provider = (IDisposable)await CreateFactory().Create("session-1", cache, TestContext.Current.CancellationToken);

        // Assert
        ((IDataProvider)provider).IsAuthorized.Should().BeFalse();
        (await cache.GetAuth(WTelegramSessionStore.SessionCacheKey)).Should().NotEqual(unreadable);
    }

    [Fact]
    public async Task Create_WithoutASessionId_Throws()
    {
        // Act
        var act = () => CreateFactory().Create(string.Empty, new RecordingConversationProviderCache(), TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>().WithParameterName("sessionId");
    }

    [Fact]
    public async Task Create_GivenUp_OpensNothing()
    {
        // Act
        var act = () => CreateFactory().Create("session-1", new RecordingConversationProviderCache(), new CancellationToken(canceled: true));

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    public static TheoryData<Exception> ConnectionFailures =>
    [
        new SocketException((int)SocketError.NetworkUnreachable),
        new IOException("Unable to read data from the transport connection"),
        new WTException("Connection lost", new SocketException((int)SocketError.ConnectionReset)),
    ];

    [Theory]
    [MemberData(nameof(ConnectionFailures))]
    public async Task ResumeSessionAsync_ConnectionFails_PassesTheFailureOn(Exception failure)
    {
        // Arrange
        await using var client = SignedInBefore(failure);

        // Act
        var act = () => WTelegramProviderFactory.ResumeSessionAsync(client);

        // Assert
        (await act.Should().ThrowAsync<Exception>()).Which.Should().BeSameAs(failure);
    }

    public static TheoryData<Exception> PassingFailures =>
    [
        new RpcException(500, "RPC_CALL_FAIL"),
        new RpcException(-503, "Timeout"),
        new RpcException(420, "FLOOD_WAIT_X", 90),
        new WTException("Could not read payload length : Connection shut down"),
        new TaskCanceledException(),
    ];

    [Theory]
    [MemberData(nameof(PassingFailures))]
    public async Task ResumeSessionAsync_FailureThatPasses_IsABrokenConnection_AndNeverSignsTheAccountOut(Exception failure)
    {
        // Arrange
        await using var client = SignedInBefore(failure);

        // Act
        var act = () => WTelegramProviderFactory.ResumeSessionAsync(client);

        // Assert
        var thrown = (await act.Should().ThrowAsync<IOException>()).Which;
        thrown.InnerException.Should().BeSameAs(failure);
        ConnectivityFault.IsTransient(thrown).Should().BeTrue("the app offers to open the account again after such a failure");
        client.Asked.Should().Equal(nameof(SchemaExtensions.Users_GetUsers));
    }

    public static TheoryData<Exception> Refusals =>
    [
        new RpcException(401, "AUTH_KEY_UNREGISTERED"),
        new RpcException(401, "SESSION_REVOKED"),
        new RpcException(404, "Auth key not found"),
        new RpcException(406, "AUTH_KEY_DUPLICATED"),
    ];

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task ResumeSessionAsync_SignInTurnedDown_LeavesTheClientSignedOut(Exception refusal)
    {
        // Arrange
        await using var client = SignedInBefore(refusal);

        // Act
        await WTelegramProviderFactory.ResumeSessionAsync(client);

        // Assert
        client.User.Should().BeNull();
        client.Asked.Should().Equal(nameof(SchemaExtensions.Users_GetUsers));
    }

    [Fact]
    public async Task ResumeSessionAsync_SessionTelegramKnows_SignsItsUserIn()
    {
        // Arrange
        await using var client = SignedInBefore(new UserBase[] { new User { id = AccountId } });

        // Act
        await WTelegramProviderFactory.ResumeSessionAsync(client);

        // Assert
        client.User.id.Should().Be(AccountId);
    }

    [Fact]
    public async Task ResumeSessionAsync_NobodySignedInYet_AsksTelegramNothing()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(_ => new InvalidOperationException());

        // Act
        await WTelegramProviderFactory.ResumeSessionAsync(client);

        // Assert
        client.Asked.Should().BeEmpty();
    }

    private static OfflineTelegramClient SignedInBefore(object answer)
    {
        var client = new OfflineTelegramClient(_ => answer);
        client.PretendConnected();
        client.PretendSignedInAs(AccountId);
        return client;
    }

    private static WTelegramProviderFactory CreateFactory(RateLimitingMode mode = RateLimitingMode.None) => new(
        new TelegramApiSettings { ApiId = AppPair.ApiId, ApiHash = AppPair.ApiHash, RateLimiting = new RateLimitingSettings { Mode = mode } },
        new RecordingApiCallRecorder());
}
