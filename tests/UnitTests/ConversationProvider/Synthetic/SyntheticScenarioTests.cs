using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Worlds;

using System.Diagnostics;
using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Synthetic;

public class SyntheticScenarioTests
{
    // Task.Delay ends on a tick of the system timer, 15.6 ms apart on Windows, so a stopwatch may find it that much short.
    private static readonly TimeSpan SystemTimerStep = TimeSpan.FromMilliseconds(20);

    [Fact]
    public async Task TheNormalAccount_GivesAChatsHistory()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var chat = await ChatAsync(provider, WorldGenerator.DailyPartner.FullName);

        // Act
        var history = await SyntheticSessions.HistoryAsync(provider, chat.InputPeer);

        // Assert
        history.Should().NotBeEmpty();
    }

    [Fact]
    public async Task TheSlowAccount_GivesEveryPageAfterItsWait()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Slow);
        var chat = await ChatAsync(provider, WorldGenerator.DailyPartner.FullName);
        var waited = Stopwatch.StartNew();

        // Act
        var page = await provider.GetRequestedMessages(MessageDownloadParameters.Of(chat, offset: 0), TestContext.Current.CancellationToken);

        // Assert
        waited.Elapsed.Should().BeGreaterThanOrEqualTo(SyntheticScenarios.SlowPageDelay - SystemTimerStep);
        page.Should().HaveCount(ProviderLimits.MessagePageSize);
    }

    [Fact]
    public async Task TheSlowAccount_GivesItsListAfterItsWait()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Slow);
        var waited = Stopwatch.StartNew();

        // Act
        var list = await provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Assert
        waited.Elapsed.Should().BeGreaterThanOrEqualTo(SyntheticScenarios.SlowListDelay - SystemTimerStep);
        list.Dialogs.Should().NotBeEmpty();
    }

    [Fact]
    public async Task TheThrottledAccount_AsksToWaitOnceAtTheSecondPage_AndThenAnswers()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Throttled);
        var chat = await ChatAsync(provider, WorldGenerator.DailyPartner.FullName);
        var first = MessageDownloadParameters.Of(chat, offset: 0);
        var second = MessageDownloadParameters.Of(chat, offset: ProviderLimits.MessagePageSize);
        await provider.GetRequestedMessages(first, TestContext.Current.CancellationToken);

        // Act
        var throttled = () => provider.GetRequestedMessages(second, TestContext.Current.CancellationToken);

        // Assert
        var failure = (await throttled.Should().ThrowAsync<ProviderThrottledException>()).Which;
        failure.RetryAfter.Should().Be(SyntheticScenarios.ThrottleWait);
        failure.MessengerName.Should().Be(SyntheticConversationProviderInfo.MessengerDisplayName);
        (await provider.GetRequestedMessages(second, TestContext.Current.CancellationToken)).Should().HaveCount(ProviderLimits.MessagePageSize);
        (await provider.GetRequestedMessages(first, TestContext.Current.CancellationToken)).Should().HaveCount(ProviderLimits.MessagePageSize);
    }

    [Fact]
    public async Task TheInterruptedAccount_BreaksOffTwiceAtTheSecondPage_AndAnswersTheThirdTry()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Interrupted);
        var chat = await ChatAsync(provider, WorldGenerator.DailyPartner.FullName);
        var second = MessageDownloadParameters.Of(chat, offset: ProviderLimits.MessagePageSize);
        await provider.GetRequestedMessages(MessageDownloadParameters.Of(chat, offset: 0), TestContext.Current.CancellationToken);
        var read = () => provider.GetRequestedMessages(second, TestContext.Current.CancellationToken);

        // Act
        var breaks = new List<Exception>();
        for (var attempt = 0; attempt < SyntheticScenarios.BreaksOfAPage; attempt++)
            breaks.Add((await read.Should().ThrowAsync<TransientProviderException>()).Which);

        // Assert
        breaks.Should().OnlyContain(failure => WorkflowRetryHelper.IsTransient(failure), "loading tries such a page again");
        (await read()).Should().HaveCount(ProviderLimits.MessagePageSize);
    }

    [Fact]
    public async Task TheFlakyAccount_FailsTheFirstReadOfItsChat_WithAnErrorNoRetryHelps_AndAnswersTheNext()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.ChatFailsFirst);
        var failing = await ChatAsync(provider, SyntheticScenarios.FailingChatPartner.FullName);
        var other = await ChatAsync(provider, WorldGenerator.DailyPartner.FullName);
        var read = () => provider.GetRequestedMessages(MessageDownloadParameters.Of(failing, offset: 0), TestContext.Current.CancellationToken);

        // Act
        var failure = (await read.Should().ThrowAsync<InvalidOperationException>()).Which;

        // Assert
        WorkflowRetryHelper.IsTransient(failure).Should().BeFalse("loading gives up on it at once");
        (await read()).Should().NotBeEmpty();
        (await SyntheticSessions.HistoryAsync(provider, other.InputPeer)).Should().NotBeEmpty();
    }

    [Fact]
    public async Task TheBrokenAccount_FailsEveryReadOfItsChat_AndAnswersForTheOthers()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.ChatFailsAlways);
        var failing = await ChatAsync(provider, SyntheticScenarios.FailingChatPartner.FullName);
        var other = await ChatAsync(provider, WorldGenerator.DailyPartner.FullName);
        var read = () => provider.GetRequestedMessages(MessageDownloadParameters.Of(failing, offset: 0), TestContext.Current.CancellationToken);

        // Act
        await read.Should().ThrowAsync<InvalidOperationException>();

        // Assert
        await read.Should().ThrowAsync<InvalidOperationException>();
        (await SyntheticSessions.HistoryAsync(provider, other.InputPeer)).Should().NotBeEmpty();
    }

    [Fact]
    public async Task TheUnlistedAccount_AsksToWaitLongerThanLoadingWaits_AtItsFirstList_AndListsTheNextTime()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.ListFailsFirst);
        var read = () => provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Act
        var failure = (await read.Should().ThrowAsync<ProviderThrottledException>()).Which;

        // Assert
        failure.RetryAfter.Should().BeGreaterThan(TimeSpan.FromMinutes(5), "loading gives up on a wait this long at once");
        (await read()).Dialogs.Should().NotBeEmpty();
    }

    [Fact]
    public async Task TheFacelessAccount_FailsPhotosReactorsAndCounters_AndGivesItsHistory()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.OptionalFails);
        var list = await provider.GetUserConversations(TestContext.Current.CancellationToken);
        var group = ConversationDescriptor.FromChat(list.Chats.First());
        var channel = ConversationDescriptor.FromChannel(list.Channels.First());
        var token = TestContext.Current.CancellationToken;

        // Act
        Func<Task>[] optional =
        [
            () => provider.GetPhoto(list.Dialogs.First().Recipient!, token),
            () => provider.GetChatPhoto(list.Chats.First(), token),
            () => provider.GetChannelPhoto(list.Channels.First(), token),
            () => provider.GetMessageReactors(group.InputPeer, "1", token),
            () => provider.GetMessageCounters(channel.InputPeer, ["1"], token),
        ];

        // Assert
        foreach (var call in optional)
            (await call.Should().ThrowAsync<InvalidOperationException>()).Which.Should().Match<Exception>(failure => !WorkflowRetryHelper.IsTransient(failure));
        (await SyntheticSessions.HistoryAsync(provider, group.InputPeer)).Should().NotBeEmpty();
    }

    [Fact]
    public async Task TheGrowingAccount_BringsNewMessagesAndANewChat_AtEveryListAfterTheFirst()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.GrowsOnRefresh);
        var before = await provider.GetUserConversations(TestContext.Current.CancellationToken);
        var partner = ConversationDescriptor.FromDialog(before.Dialogs.Single(dialog => dialog.Recipient!.FullName == WorldGenerator.DailyPartner.FullName));
        var partnerBefore = await NewestIdAsync(provider, partner);

        // Act
        var after = await provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Assert
        after.Dialogs.Select(dialog => dialog.Recipient!.FullName).Except(before.Dialogs.Select(dialog => dialog.Recipient!.FullName))
            .Should().Equal(SyntheticWorld.NewcomerOf(1).FullName);
        (await NewestIdAsync(provider, partner)).Should().Be(partnerBefore + 2);
        after.Channels.Single(channel => channel.Title == WorldGenerator.UnsignedChannelName).LastMessageDate
            .Should().BeAfter(before.Channels.Single(channel => channel.Title == WorldGenerator.UnsignedChannelName).LastMessageDate!.Value);
    }

    [Fact]
    public async Task TheGrowingAccount_GrowsTheSameWayInEverySession()
    {
        // Arrange
        var first = await SyntheticSessions.SignedInAsync(SyntheticScenarios.GrowsOnRefresh);
        var second = await SyntheticSessions.SignedInAsync(SyntheticScenarios.GrowsOnRefresh);
        foreach (var provider in new[] { first, second })
            for (var read = 0; read < 3; read++)
                await provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Act
        var firstHistory = await SyntheticSessions.HistoryAsync(first, (await ChatAsync(first, WorldGenerator.SmallGroupName)).InputPeer);
        var secondHistory = await SyntheticSessions.HistoryAsync(second, (await ChatAsync(second, WorldGenerator.SmallGroupName)).InputPeer);

        // Assert
        firstHistory.Select(message => (message.MessageId, message.Date, message.Text)).Should().Equal(secondHistory.Select(message => (message.MessageId, message.Date, message.Text)));
    }

    [Fact]
    public async Task TheFaultyAccount_FailsEveryListWithAnErrorNoProviderWords()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.UnexpectedFailure);
        var read = () => provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Act
        var first = (await read.Should().ThrowAsync<InvalidOperationException>()).Which;

        // Assert
        WorkflowRetryHelper.IsTransient(first).Should().BeFalse();
        await read.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task TheGoldenAccount_ServesTheHandCountedWorldAlone_UnderItsOwnersName()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Golden);

        // Act
        var conversations = await SyntheticSessions.ConversationsAsync(provider);
        var owner = await provider.GetUserInfo(TestContext.Current.CancellationToken);

        // Assert
        conversations.Select(conversation => conversation.Title).Should().BeEquivalentTo(
            [GoldenWorld.Leo.FullName, GoldenWorld.Ivy.FullName, GoldenWorld.GroupName, GoldenWorld.ChannelName]);
        owner.FullName.Should().Be(GoldenWorld.Owner.FullName);
    }

    private static async Task<ConversationDescriptor> ChatAsync(IDataProvider provider, string title) =>
        (await SyntheticSessions.ConversationsAsync(provider)).Single(conversation => conversation.Title == title);

    private static async Task<long> NewestIdAsync(IDataProvider provider, ConversationDescriptor chat)
    {
        var newest = await provider.GetLastMessageContainer(chat.InputPeer, TestContext.Current.CancellationToken);
        return long.Parse(newest.Messages.Single().MessageId, CultureInfo.InvariantCulture);
    }
}
