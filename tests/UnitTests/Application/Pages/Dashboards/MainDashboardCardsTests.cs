using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dashboards;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dashboards;

public class MainDashboardCardsTests
{
    [Fact]
    public void BuildCards_WithAllConversationLists_LinksEveryCardToItsOwnList()
    {
        // Arrange
        DtoDialog[] dialogs =
        [
            new() { Id = "user-1", Recipient = new DtoUser { IsBot = false } },
            new() { Id = "user-2", Recipient = new DtoUser { IsBot = false } },
            new() { Id = "bot-1", Recipient = new DtoUser { IsBot = true } },
        ];
        DtoChat[] chats = [new() { Id = "chat-1" }, new() { Id = "chat-2" }, new() { Id = "chat-3" }];
        DtoChannel[] channels = [new() { Id = "channel-1" }];

        // Act
        var cards = MainDashboardComponent.BuildCards(dialogs, chats, channels, isListLoaded: true);

        // Assert
        cards.Select(card => (card.ConversationType, card.ConversationsCount, card.Url)).Should().Equal(
            ("Private chats", 2, AppRoutes.Dialogs),
            ("Bots", 1, AppRoutes.Bots),
            ("Groups", 3, AppRoutes.Groups),
            ("Channels", 1, AppRoutes.Channels));
    }

    [Fact]
    public void BuildCards_WhileTheListLoads_KeepsEveryCardWithoutACount()
    {
        // Arrange & Act
        var cards = MainDashboardComponent.BuildCards(dialogs: [], chats: [], channels: [], isListLoaded: false);

        // Assert
        cards.Select(card => (card.ConversationType, card.ConversationsCount)).Should().Equal(
            ("Private chats", null),
            ("Bots", null),
            ("Groups", null),
            ("Channels", null));
    }

    [Fact]
    public void BuildCards_WithAnEmptyLoadedList_CountsZero()
    {
        // Arrange & Act
        var cards = MainDashboardComponent.BuildCards(dialogs: [], chats: [], channels: [], isListLoaded: true);

        // Assert
        cards.Select(card => card.ConversationsCount).Should().Equal(0, 0, 0, 0);
    }

    [Fact]
    public void BuildCards_LeaveOutTheKindsOfConversationTheMessengerDoesNotHave()
    {
        // Act
        var cards = MainDashboardComponent.BuildCards(
            dialogs: [], chats: [], channels: [], isListLoaded: true,
            offers: kind => kind is ConversationKinds.Private or ConversationKinds.Groups);

        // Assert
        cards.Select(card => card.ConversationType).Should().Equal("Private chats", "Groups");
    }

    [Fact]
    public void BuildCards_CountTheKeptChatsOfEachList_FromItsOwnStore_AndTakeItsLastMessage()
    {
        // Arrange
        var earlier = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var later = new DateTime(2026, 12, 2, 18, 0, 0, DateTimeKind.Utc);
        DtoDialog[] dialogs =
        [
            new() { Id = "user-1", Recipient = new DtoUser { IsBot = false }, LastMessageDate = earlier },
            new() { Id = "user-2", Recipient = new DtoUser { IsBot = false }, LastMessageDate = later },
            new() { Id = "bot-1", Recipient = new DtoUser { IsBot = true } },
        ];
        DtoChat[] chats = [new() { Id = "chat-1", LastMessageDate = earlier }];
        DtoChannel[] channels = [new() { Id = "chat-1", LastMessageDate = later }];
        var kept = new MainDashboardComponent.KeptChats(
            new HashSet<string> { "user-2", "chat-1", "gone" },
            new HashSet<string> { "chat-1" },
            new HashSet<string>());

        // Act
        var cards = MainDashboardComponent.BuildCards(dialogs, chats, channels, isListLoaded: true, kept: kept);

        // Assert
        cards.Select(card => (card.ConversationType, card.KeptCount, card.LastMessageUtc)).Should().Equal(
            ("Private chats", 1, later),
            ("Bots", 0, null),
            ("Groups", 1, earlier),
            ("Channels", 0, later));
    }

    [Fact]
    public void BuildCards_WithoutKeptChats_CountNone()
    {
        // Arrange & Act
        var cards = MainDashboardComponent.BuildCards([new DtoDialog { Id = "user-1", Recipient = new DtoUser() }], [], [], isListLoaded: true);

        // Assert
        cards.Should().OnlyContain(card => card.KeptCount == null);
    }

    [Theory]
    [InlineData(8, "02.12.2026", false, "8 downloaded · last message 02.12.2026")]
    [InlineData(null, "02.12.2026", false, "last message 02.12.2026")]
    [InlineData(2, "02.12.2026", true, "2 downloaded · last post 02.12.2026")]
    [InlineData(0, null, false, "0 downloaded")]
    [InlineData(null, null, true, null)]
    public void FactsLine_TellsTheKeptChatsWhereKnown_AndTheLastMessageOrPost(int? kept, string? lastDay, bool isChannels, string? expected)
    {
        // Act & Assert
        MainDashboardComponent.FactsLine(kept, lastDay, isChannels).Should().Be(expected);
    }
}
