using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services;

public class RateLimitedTelegramApiClientTests
{
    private static readonly TimeSpan CompletionBudget = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task GetUserInfo_ForwardsCallAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var expected = new DtoUser { Id = "1" };
        var innerClient = new FakeTelegramApiClient { UserInfo = expected };
        using var client = CreateClient(innerClient);

        // Act
        var actual = await client.GetUserInfo(cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        innerClient.GetUserInfoToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetUserInfoById_ForwardsParametersAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var expected = new DtoUser { Id = "2" };
        var innerClient = new FakeTelegramApiClient { UserInfoById = expected };
        using var client = CreateClient(innerClient);

        // Act
        var actual = await client.GetUserInfo(10, 20, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        innerClient.GetUserInfoByIdUserId.Should().Be(10);
        innerClient.GetUserInfoByIdAccessHash.Should().Be(20);
        innerClient.GetUserInfoByIdToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetUserConversations_ForwardsCallAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var expected = new DtoUserConversations();
        var innerClient = new FakeTelegramApiClient { Conversations = expected };
        using var client = CreateClient(innerClient);

        // Act
        var actual = await client.GetUserConversations(cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        innerClient.GetUserConversationsToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetPhotoBytes_ForwardsUserAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var user = new DtoUser { Id = "3" };
        var expected = new byte[] { 1, 2 };
        var innerClient = new FakeTelegramApiClient { PhotoBytes = expected };
        using var client = CreateClient(innerClient);

        // Act
        var actual = await client.GetPhotoBytes(user, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        innerClient.GetPhotoUser.Should().BeSameAs(user);
        innerClient.GetPhotoToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetHistoryPage_ForwardsParametersAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var inputPeer = new DtoInputPeer { Id = "4" };
        var expected = new[] { new DtoMessage { MessageId = "5" } };
        var innerClient = new FakeTelegramApiClient { NewMessages = expected };
        using var client = CreateClient(innerClient);

        // Act
        var actual = await client.GetHistoryPage(inputPeer, "7", 8, 6, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        innerClient.NewMessagesInputPeer.Should().BeSameAs(inputPeer);
        innerClient.NewMessagesLastMessageId.Should().Be("7");
        innerClient.NewMessagesOffset.Should().Be(8);
        innerClient.NewMessagesMinId.Should().Be(6);
        innerClient.NewMessagesToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetLastMessageContainer_ForwardsInputPeerAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var inputPeer = new DtoInputPeer { Id = "9" };
        var expected = new DtoMessagesContainer { Count = 1 };
        var innerClient = new FakeTelegramApiClient { LastMessageContainer = expected };
        using var client = CreateClient(innerClient);

        // Act
        var actual = await client.GetLastMessageContainer(inputPeer, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        innerClient.LastMessageInputPeer.Should().BeSameAs(inputPeer);
        innerClient.LastMessageToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetChatRoster_ForwardsTheGroupAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var expected = new DtoChatRoster { Users = [new DtoUser { Id = "10" }] };
        var innerClient = new FakeTelegramApiClient { ChatRoster = expected };
        using var client = CreateClient(innerClient);

        var group = new DtoInputPeer { Id = "42", PeerType = DtoInputPeerType.Supergroup, AccessHash = "7" };

        // Act
        var actual = await client.GetChatRoster(group, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        innerClient.GetChatRosterGroup.Should().BeSameAs(group);
        innerClient.GetChatRosterToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task SendCode_ForwardsPhoneAndReturnsDelivery()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var innerClient = new FakeTelegramApiClient { SentDelivery = new CodeDelivery(CodeChannel.App, CodeLength: 5) };
        using var client = CreateClient(innerClient);

        // Act
        var actual = await client.SendCode("+1", cts.Token);

        // Assert
        actual.Should().BeSameAs(innerClient.SentDelivery);
        innerClient.SendCodePhone.Should().Be("+1");
        innerClient.SendCodeToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task ResendCode_ForwardsPhoneAndReturnsDelivery()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var innerClient = new FakeTelegramApiClient { ResentDelivery = new CodeDelivery(CodeChannel.Sms, CodeLength: 5) };
        using var client = CreateClient(innerClient);

        // Act
        var actual = await client.ResendCode("+1", cts.Token);

        // Assert
        actual.Should().BeSameAs(innerClient.ResentDelivery);
        innerClient.ResendCodePhone.Should().Be("+1");
        innerClient.ResendCodeToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task AcceptCode_ForwardsParametersAndReturnsUser()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var expected = new DtoUser { Id = "11" };
        var innerClient = new FakeTelegramApiClient { AcceptCodeUser = expected };
        using var client = CreateClient(innerClient);

        // Act
        var actual = await client.AcceptCode("+1", "123", cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        innerClient.AcceptedPhone.Should().Be("+1");
        innerClient.AcceptedCode.Should().Be("123");
        innerClient.AcceptCodeToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task AcceptPassword_ForwardsPasswordAndReturnsUser()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var expected = new DtoUser { Id = "12" };
        var innerClient = new FakeTelegramApiClient { AcceptPasswordUser = expected };
        using var client = CreateClient(innerClient);

        // Act
        var actual = await client.AcceptPassword("pwd", cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        innerClient.AcceptedPassword.Should().Be("pwd");
        innerClient.AcceptPasswordToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task ForwardingMethods_WithZeroMinDelay_RunDeterministicallyWithoutWallClockAssertions()
    {
        // Arrange
        var innerClient = new FakeTelegramApiClient();
        using var client = CreateClient(innerClient);

        // Act
        await client.GetUserInfo(TestContext.Current.CancellationToken);
        await client.GetUserConversations(TestContext.Current.CancellationToken);
        await client.SendCode("+1", TestContext.Current.CancellationToken);

        // Assert
        innerClient.Calls.Should().Equal(
            nameof(ITelegramApiClient.GetUserInfo),
            nameof(ITelegramApiClient.GetUserConversations),
            nameof(ITelegramApiClient.SendCode));
    }

    [Fact]
    public async Task WaitForRateLimit_FullWindow_HoldsTheNextCallUntilTheOldestAdmissionAgesOut()
    {
        // Arrange
        var time = new FakeTimeProvider();
        var innerClient = new FakeTelegramApiClient();
        using var client = CreateClient(innerClient, time, requestsPerWindow: 10);
        for (var i = 0; i < 10; i++)
            await client.GetUserInfo(TestContext.Current.CancellationToken);

        // Act
        var next = client.GetUserInfo(TestContext.Current.CancellationToken);
        time.Advance(TimeSpan.FromMilliseconds(999));

        // Assert
        next.IsCompleted.Should().BeFalse();
        time.Advance(TimeSpan.FromMilliseconds(1));
        await next.WaitAsync(CompletionBudget, TestContext.Current.CancellationToken);
        innerClient.Calls.Should().HaveCount(11);
    }

    [Fact]
    public async Task WaitForRateLimit_WithMinDelay_SpacesConsecutiveCalls()
    {
        // Arrange
        var time = new FakeTimeProvider();
        var innerClient = new FakeTelegramApiClient();
        using var client = CreateClient(innerClient, time, minDelayMs: 300);
        await client.GetUserInfo(TestContext.Current.CancellationToken);

        // Act
        var next = client.GetUserInfo(TestContext.Current.CancellationToken);
        time.Advance(TimeSpan.FromMilliseconds(299));

        // Assert
        next.IsCompleted.Should().BeFalse();
        time.Advance(TimeSpan.FromMilliseconds(1));
        await next.WaitAsync(CompletionBudget, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task WaitForRateLimit_UnderConcurrentLoadExceedingWindow_AllRequestsComplete()
    {
        // Arrange: a tight window so most calls must wait and re-check the window concurrently. Admission must still
        // drain to completion rather than deadlock.
        var time = new FakeTimeProvider();
        var innerClient = new FakeTelegramApiClient();
        using var client = CreateClient(innerClient, time, requestsPerWindow: 10);

        // Act: fire far more concurrent requests than fit in a single window, and let window after window pass.
        var tasks = Enumerable.Range(0, 25)
            .Select(_ => client.GetUserInfo(TestContext.Current.CancellationToken))
            .ToArray();
        var all = Task.WhenAll(tasks);
        var budget = Task.Delay(CompletionBudget, TestContext.Current.CancellationToken);
        while (!all.IsCompleted && !budget.IsCompleted)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            await Task.WhenAny(all, Task.Delay(TimeSpan.FromMilliseconds(10), TestContext.Current.CancellationToken));
        }

        // Assert: they all complete instead of stalling, and no faster than the window allows.
        tasks.Should().OnlyContain(task => task.IsCompletedSuccessfully);
        time.GetUtcNow().Should().BeOnOrAfter(time.Start + TimeSpan.FromSeconds(2));
    }

    private static RateLimitedTelegramApiClient CreateClient(
        FakeTelegramApiClient innerClient, FakeTimeProvider? time = null, int requestsPerWindow = 100, int minDelayMs = 0)
    {
        return new RateLimitedTelegramApiClient(innerClient, new RateLimitingSettings
        {
            RequestsPerWindow = requestsPerWindow,
            WindowSizeSeconds = 1,
            MinDelayBetweenRequestsMs = minDelayMs,
        }, time ?? new FakeTimeProvider());
    }
}
