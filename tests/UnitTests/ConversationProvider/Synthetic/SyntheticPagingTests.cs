using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.TestData.Generation;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Synthetic;

public class SyntheticPagingTests
{
    [Fact]
    public async Task ReadingEveryChatPageByPage_GivesEachOfItsMessagesOnce_InTheOrderOfTheirIds()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);

        foreach (var conversation in await SyntheticSessions.ConversationsAsync(provider))
        {
            var count = (await provider.GetLastMessageContainer(conversation.InputPeer, TestContext.Current.CancellationToken)).Count;

            // Act
            var history = await SyntheticSessions.HistoryAsync(provider, conversation.InputPeer);

            // Assert
            var ids = history.Select(message => long.Parse(message.MessageId, CultureInfo.InvariantCulture)).ToList();
            ids.Should().Equal(Enumerable.Range(1, count).Reverse().Select(id => (long)id), "{0} is read newest first, each message once", conversation.Title);
            history.Select(message => message.Date).Should().BeInDescendingOrder("ids grow with time in {0}", conversation.Title);
        }
    }

    [Fact]
    public async Task EveryPageBeforeTheLast_IsFull()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var largest = (await SyntheticSessions.ConversationsAsync(provider)).First(conversation => conversation.Title == WorldGenerator.LargeGroupName);

        // Act
        var first = await provider.GetRequestedMessages(MessageDownloadParameters.Of(largest, offset: 0), TestContext.Current.CancellationToken);
        var second = await provider.GetRequestedMessages(
            MessageDownloadParameters.Of(largest, offset: ProviderLimits.MessagePageSize), TestContext.Current.CancellationToken);

        // Assert
        first.Should().HaveCount(ProviderLimits.MessagePageSize);
        second.Should().HaveCount(ProviderLimits.MessagePageSize);
    }

    [Fact]
    public async Task AMinimumId_GivesOnlyTheMessagesAfterIt()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var chat = (await SyntheticSessions.ConversationsAsync(provider)).First(conversation => conversation.Title == WorldGenerator.DailyPartner.FullName);
        var count = await provider.GetMessagesCount(chat.InputPeer, TestContext.Current.CancellationToken);
        var minimum = count - 150;

        // Act
        var newer = await SyntheticSessions.HistoryAsync(provider, chat.InputPeer, minMessageId: minimum.ToString(CultureInfo.InvariantCulture));

        // Assert
        newer.Select(message => int.Parse(message.MessageId, CultureInfo.InvariantCulture))
            .Should().Equal(Enumerable.Range(minimum + 1, 150).Reverse());
    }

    [Fact]
    public async Task ALastId_GivesNothingAboveIt()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var chat = (await SyntheticSessions.ConversationsAsync(provider)).First(conversation => conversation.Title == WorldGenerator.DailyPartner.FullName);

        // Act
        var page = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = chat.InputPeer, LastMessageId = "250", Offset = 200 }, TestContext.Current.CancellationToken);

        // Assert
        page.Select(message => message.MessageId).Should().Equal(Enumerable.Range(1, 50).Reverse().Select(id => id.ToString(CultureInfo.InvariantCulture)));
    }

    [Fact]
    public async Task EveryAnswer_IsANewObject_SoWhatTheAppWritesIntoOneLeavesTheNextAsItWas()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var chat = (await SyntheticSessions.ConversationsAsync(provider)).First(conversation => conversation.Title == WorldGenerator.DailyPartner.FullName);
        var parameters = MessageDownloadParameters.Of(chat, offset: 0);
        var first = await provider.GetRequestedMessages(parameters, TestContext.Current.CancellationToken);
        foreach (var message in first)
            message.ReactorsFetched = !message.ReactorsFetched;

        // Act
        var again = await provider.GetRequestedMessages(parameters, TestContext.Current.CancellationToken);

        // Assert
        again.Select(message => message.ReactorsFetched).Should().NotEqual(first.Select(message => message.ReactorsFetched));
    }
}
