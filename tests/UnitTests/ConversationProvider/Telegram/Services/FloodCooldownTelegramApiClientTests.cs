using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services;

public class FloodCooldownTelegramApiClientTests
{
    private static readonly TimeSpan CompletionBudget = TimeSpan.FromSeconds(5);
    private static readonly DtoInputPeer Peer = new() { Id = "7", PeerType = DtoInputPeerType.User };

    [Fact]
    public async Task GetHistoryPage_ReachesTheClient()
    {
        // Arrange
        var innerClient = new FakeTelegramApiClient();
        using var client = new FloodCooldownTelegramApiClient(innerClient);

        // Act
        await client.GetHistoryPage(Peer, lastMessageId: null, offset: 0, minId: 0, TestContext.Current.CancellationToken);

        // Assert
        innerClient.Calls.Should().Equal(nameof(ITelegramApiClient.GetHistoryPage));
    }

    [Fact]
    public async Task GetHistoryPage_AlreadyCancelled_WithoutACooldown_NeverReachesTheClient()
    {
        // Arrange
        var innerClient = new FakeTelegramApiClient();
        using var client = new FloodCooldownTelegramApiClient(innerClient);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act
        var act = () => client.GetHistoryPage(Peer, lastMessageId: null, offset: 0, minId: 0, cts.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        innerClient.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task GetHistoryPage_CancelledDuringTheCooldown_NeverReachesTheClient()
    {
        // Arrange
        var innerClient = new FakeTelegramApiClient { NextDataCallException = new RpcException(420, "FLOOD_WAIT_X", 30) };
        using var client = new FloodCooldownTelegramApiClient(innerClient);
        var flooded = () => client.GetUserInfo(TestContext.Current.CancellationToken);
        await flooded.Should().ThrowAsync<RpcException>();
        using var cts = new CancellationTokenSource();
        var page = client.GetHistoryPage(Peer, lastMessageId: null, offset: 0, minId: 0, cts.Token);

        // Act
        await cts.CancelAsync();
        var act = async () => await page.WaitAsync(CompletionBudget, TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        innerClient.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task GetMessageCounters_Refused_HoldsUpNoOtherCall()
    {
        // Arrange
        var innerClient = new FakeTelegramApiClient { NextDataCallException = new RpcException(420, "FLOOD_WAIT_X", 30) };
        using var client = new FloodCooldownTelegramApiClient(innerClient);
        var refused = () => client.GetMessageCounters(Peer, ["1"], TestContext.Current.CancellationToken);
        await refused.Should().ThrowAsync<RpcException>();

        // Act
        await client.GetHistoryPage(Peer, lastMessageId: null, offset: 0, minId: 0, TestContext.Current.CancellationToken)
            .WaitAsync(CompletionBudget, TestContext.Current.CancellationToken);

        // Assert
        innerClient.Calls.Should().Equal(nameof(ITelegramApiClient.GetHistoryPage));
    }

    [Fact]
    public async Task GetMessageCounters_DuringACooldown_DoesNotWait()
    {
        // Arrange
        var innerClient = new FakeTelegramApiClient { NextDataCallException = new RpcException(420, "FLOOD_WAIT_X", 30) };
        using var client = new FloodCooldownTelegramApiClient(innerClient);
        var flooded = () => client.GetUserInfo(TestContext.Current.CancellationToken);
        await flooded.Should().ThrowAsync<RpcException>();

        // Act
        await client.GetMessageCounters(Peer, ["1"], TestContext.Current.CancellationToken)
            .WaitAsync(CompletionBudget, TestContext.Current.CancellationToken);

        // Assert
        innerClient.Calls.Should().Equal(nameof(ITelegramApiClient.GetMessageCounters));
    }
}
