using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Service;

public sealed class WTelegramConnectionTests : IDisposable
{
    private const int DefaultDataCenter = 2;
    private const int AnotherDataCenter = 4;

    // Far above what any of these calls takes, and below the forever a call over a dead connection waits.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly List<LoopbackTelegramClient> _clients = [];

    private static CancellationToken TestEnd => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ACall_AfterTheConnectionWasLost_GoesOverANewOneOnceTheNetworkIsBack()
    {
        // Arrange
        var (client, provider) = await ConnectedAsync();
        client.IsNetworkUp = false;
        await client.DropConnectionAsync().WaitAsync(Patience, TestEnd);

        // Act
        var whileDown = () => provider.GetUserInfo(TestEnd).WaitAsync(Patience, TestEnd);
        await whileDown.Should().ThrowAsync<TransientProviderException>();
        await whileDown.Should().ThrowAsync<TransientProviderException>("no try leaves the client waiting for the one before");
        client.IsNetworkUp = true;
        var user = await provider.GetUserInfo(TestEnd).WaitAsync(Patience, TestEnd);

        // Assert
        user.FirstName.Should().Be("Olive");
        client.Disconnected.Should().BeFalse();
    }

    [Fact]
    public async Task ACallUnderway_WhenTheConnectionDrops_EndsAsWorthAnotherTry()
    {
        // Arrange
        var (client, provider) = await ConnectedAsync(answersCalls: false);
        var call = provider.GetUserInfo(TestEnd);

        // Act
        await client.DropConnectionAsync().WaitAsync(Patience, TestEnd);

        // Assert
        var ended = () => call.WaitAsync(Patience, TestEnd);
        await ended.Should().ThrowAsync<TransientProviderException>();
    }

    [Fact]
    public async Task CallsMadeTogether_AfterTheConnectionWasLost_ShareOneNewConnection()
    {
        // Arrange
        var (client, provider) = await ConnectedAsync();
        await client.DropConnectionAsync().WaitAsync(Patience, TestEnd);
        client.Addresses.Clear();

        // Act
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => provider.GetUserInfo(TestEnd))).WaitAsync(Patience, TestEnd);

        // Assert
        client.Addresses.Should().ContainSingle();
    }

    [Fact]
    public async Task ACallItsCallerGivesUp_WhileTheConnectionIsOpening_IsCanceled_AndTheConnectionOpensForTheOthers()
    {
        // Arrange
        var (client, provider) = await ConnectedAsync();
        await client.DropConnectionAsync().WaitAsync(Patience, TestEnd);
        var handshake = new TaskCompletionSource();
        client.Handshake = handshake.Task;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestEnd);
        var givenUp = provider.GetUserInfo(stop.Token);
        var other = provider.GetUserInfo(TestEnd);

        // Act
        await stop.CancelAsync();

        // Assert
        var canceled = () => givenUp.WaitAsync(Patience, TestEnd);
        await canceled.Should().ThrowAsync<OperationCanceledException>();
        handshake.SetResult();
        (await other.WaitAsync(Patience, TestEnd)).FirstName.Should().Be("Olive");
    }

    [Fact]
    public async Task OpeningAgain_WithTheNetworkDown_NeverLeavesTheDataCenterTheAccountIsKeptIn()
    {
        // Arrange
        var (client, provider) = await ConnectedAsync(AnotherDataCenter);
        client.IsNetworkUp = false;
        await client.DropConnectionAsync().WaitAsync(Patience, TestEnd);
        client.Addresses.Clear();

        // Act
        var whileDown = () => provider.GetUserInfo(TestEnd).WaitAsync(Patience, TestEnd);
        await whileDown.Should().ThrowAsync<TransientProviderException>();
        client.IsNetworkUp = true;
        await provider.GetUserInfo(TestEnd).WaitAsync(Patience, TestEnd);

        // Assert
        client.Addresses.Should().OnlyContain(address => address == client.OwnAddress,
            "the default server is of data center 2, where an account of another one is not signed in");
    }

    [Fact]
    public async Task ReopenIfLostAsync_AfterDisposal_OpensNothing()
    {
        // Arrange
        var client = Loopback(DefaultDataCenter, answersCalls: true);
        await client.ConnectAsync();
        using var connection = new WTelegramConnection(client);
        await client.DropConnectionAsync().WaitAsync(Patience, TestEnd);
        connection.Dispose();

        // Act
        var act = () => connection.ReopenIfLostAsync(TestEnd);

        // Assert
        await act.Should().ThrowAsync<ObjectDisposedException>();
    }

    private async Task<(LoopbackTelegramClient Client, TelegramDataProvider Provider)> ConnectedAsync(
        int dataCenter = DefaultDataCenter, bool answersCalls = true)
    {
        var client = Loopback(dataCenter, answersCalls);
        await client.ConnectAsync();
        var apiClient = new WTelegramApiClient(client);
        return (client, new TelegramDataProvider(new ReconnectingTelegramApiClient(apiClient, apiClient.ReopenIfLostAsync)));
    }

    private LoopbackTelegramClient Loopback(int dataCenter, bool answersCalls)
    {
        const long userId = 42;
        var client = new LoopbackTelegramClient(dataCenter, _ => answersCalls
            ? new Users_UserFull
            {
                full_user = new UserFull { id = userId },
                chats = [],
                users = new Dictionary<long, User> { [userId] = new() { id = userId, first_name = "Olive" } },
            }
            : null);
        _clients.Add(client);
        return client;
    }

    public void Dispose()
    {
        foreach (var client in _clients)
        {
            client.CloseServer();
            client.Dispose();
        }
    }
}
