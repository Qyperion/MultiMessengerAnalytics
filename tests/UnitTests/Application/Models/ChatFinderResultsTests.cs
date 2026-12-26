using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ChatFinderResultsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankQuery_FindsNothing(string? query)
    {
        // Arrange
        var appState = CreateAppState();
        appState.Dialogs = [Dialog("1", "Sandra")];

        // Act
        var groups = ChatFinderResults.Find(appState, query);

        // Assert
        groups.Should().BeEmpty();
    }

    [Fact]
    public void Hits_AreGroupedInTheMenusOrder_WithTheirCounts()
    {
        // Arrange
        var appState = CreateAppState();
        appState.Channels = [Channel("10", "Andes daily")];
        appState.Chats = [Chat("20", "Band practice"), Chat("21", "Grand plans")];
        appState.Dialogs = [Dialog("30", "Sandra"), Dialog("31", "HandyBot", isBot: true), Dialog("32", "Olena")];

        // Act
        var groups = ChatFinderResults.Find(appState, "and");

        // Assert
        groups.Select(group => (group.List, group.Count)).Should().Equal(
            (ConversationLists.PrivateChats, 1),
            (ConversationLists.Bots, 1),
            (ConversationLists.Groups, 2),
            (ConversationLists.Channels, 1));
    }

    [Fact]
    public void AGroupAndAChannelWithoutATitle_AreFoundByNoName()
    {
        // Arrange
        var appState = CreateAppState();
        appState.Channels = [Channel("10", string.Empty)];
        appState.Chats = [Chat("20", string.Empty)];

        // Act
        var hits = ChatFinderResults.Find(appState, "no name").SelectMany(group => group.Hits);

        // Assert
        hits.Select(hit => hit.Name).Should().Equal("No name · 20", "No name · 10");
    }

    [Fact]
    public void NamesThatStartWithTheQuery_ComeFirst_ThenTheBusiest()
    {
        // Arrange
        var appState = CreateAppState();
        appState.Dialogs =
        [
            Dialog("1", "Sandra", messages: 500),
            Dialog("2", "Andy", messages: 3),
            Dialog("3", "Miranda"),
            Dialog("4", "Andrew", messages: 40),
        ];

        // Act
        var hits = ChatFinderResults.Find(appState, "AND").Single().Hits;

        // Assert
        hits.Select(hit => hit.Name).Should().Equal("Andrew", "Andy", "Sandra", "Miranda");
    }

    [Fact]
    public void AGroupShowsFourHits_AndCountsThemAll()
    {
        // Arrange
        var appState = CreateAppState();
        appState.Chats = [.. Enumerable.Range(1, 6).Select(i => Chat($"{i}", $"Team {i}"))];

        // Act
        var group = ChatFinderResults.Find(appState, "team").Single();

        // Assert
        group.Count.Should().Be(6);
        group.Hits.Should().HaveCount(ChatFinderResults.HitsPerGroup);
        group.HasMore.Should().BeTrue();
    }

    [Fact]
    public void Stops_RunThroughAGroupsChats_ThenItsShowAll_OnlyWhereItHoldsMore()
    {
        // Arrange
        var appState = CreateAppState();
        appState.Dialogs = [.. Enumerable.Range(1, 5).Select(i => Dialog($"{i}", $"Andy {i}", messages: 10 - i))];
        appState.Chats = [Chat("20", "Band practice")];
        var groups = ChatFinderResults.Find(appState, "and");

        // Act
        var stops = ChatFinderResults.StopsOf(groups);

        // Assert
        stops.Select(stop => (stop.Group.List, stop.Hit?.Name)).Should().Equal(
            (ConversationLists.PrivateChats, "Andy 1"),
            (ConversationLists.PrivateChats, "Andy 2"),
            (ConversationLists.PrivateChats, "Andy 3"),
            (ConversationLists.PrivateChats, "Andy 4"),
            (ConversationLists.PrivateChats, null),
            (ConversationLists.Groups, "Band practice"));
    }

    [Fact]
    public void TheMatch_IsMarkedInTheName_WhateverItsCase()
    {
        // Arrange
        var appState = CreateAppState();
        appState.Dialogs = [Dialog("1", "Олександр")];

        // Act
        var hit = ChatFinderResults.Find(appState, "ЛЕКС").Single().Hits.Single();

        // Assert
        hit.NameMatch.Should().Be(new TextMatch(1, 4));
        hit.UserName.Should().BeNull();
    }

    [Theory]
    [InlineData("ann_h")]
    [InlineData("@ann_h")]
    public void FromASourceOfContacts_AHandleFindsItsChat(string query)
    {
        // Arrange
        var appState = CreateAppState();
        appState.Dialogs = [Dialog("1", "Ann", userName: "ann_handle")];

        // Act
        var hit = ChatFinderResults.Find(appState, query).Single().Hits.Single();

        // Assert
        hit.UserName.Should().Be("ann_handle");
        hit.UserNameMatch.Should().Be(new TextMatch(0, 5));
    }

    [Fact]
    public void FromASourceWithoutContacts_AHandleFindsNobody()
    {
        // Arrange
        var appState = CreateAppState(data: ProviderSets.AllData & ~ProviderData.PeopleContacts);
        appState.Dialogs = [Dialog("1", "Ann", userName: "ann_handle")];
        appState.Channels = [Channel("2", "News", userName: "ann_handle_news")];

        // Act
        var groups = ChatFinderResults.Find(appState, "ann_handle");

        // Assert
        groups.Should().BeEmpty();
    }

    [Fact]
    public void AKindTheMessengerDoesNotHave_GetsNoGroup()
    {
        // Arrange
        var appState = CreateAppState(kinds: ConversationKinds.Private | ConversationKinds.Groups);
        appState.Chats = [Chat("1", "Rivers")];
        appState.Channels = [Channel("2", "River news")];

        // Act
        var groups = ChatFinderResults.Find(appState, "river");

        // Assert
        groups.Should().ContainSingle().Which.List.Should().Be(ConversationLists.Groups);
    }

    [Fact]
    public void AGroupAndAChannelOfOneId_KeepTheirOwnRoutes()
    {
        // Arrange
        var appState = CreateAppState();
        appState.Chats = [Chat("42", "Hiking crew")];
        appState.Channels = [Channel("42", "Hiking news")];

        // Act
        var hits = ChatFinderResults.Find(appState, "hiking").SelectMany(group => group.Hits).ToList();

        // Assert
        hits.Select(hit => hit.Route).Should().Equal(AppRoutes.DialogLoading("42"), AppRoutes.ChannelLoading("42"));
    }

    [Fact]
    public void TheChatWithOneself_IsFoundByTheNameTheListsGiveIt()
    {
        // Arrange
        var appState = CreateAppState();
        appState.User = new DtoUser { Id = TestPeople.OwnerId };
        appState.Dialogs = [Dialog(TestPeople.OwnerId, "Owner Name")];

        // Act
        var hit = ChatFinderResults.Find(appState, appState.Services.OwnChatName[..4]).Single().Hits.Single();

        // Assert
        hit.IsSavedMessages.Should().BeTrue();
        hit.Name.Should().Be(appState.Services.OwnChatName);
    }

    [Theory]
    [InlineData(true, 12)]
    [InlineData(false, null)]
    public void AGroupsMembers_AreShownOnlyWhereTheSourceTellsTheRoster(bool tellsRoster, int? shown)
    {
        // Arrange
        var appState = CreateAppState(data: tellsRoster ? ProviderSets.AllData : ProviderSets.AllData & ~(ProviderData.Roster | ProviderData.RosterJoins));
        appState.Chats = [Chat("1", "Choir", members: 12)];

        // Act
        var hit = ChatFinderResults.Find(appState, "choir").Single().Hits.Single();

        // Assert
        hit.MembersCount.Should().Be(shown);
    }

    [Fact]
    public void EveryCall_ReadsTheConversationArraysAnew()
    {
        // Arrange
        var appState = CreateAppState();
        appState.Chats = [Chat("1", "Old crew")];
        ChatFinderResults.Find(appState, "crew");

        // Act
        appState.Chats = [Chat("2", "New crew")];
        var hit = ChatFinderResults.Find(appState, "crew").Single().Hits.Single();

        // Assert
        hit.Id.Should().Be("2");
    }

    private static ScopedAppState CreateAppState(ProviderData? data = null, ConversationKinds? kinds = null)
    {
        var appState = new ScopedAppState();
        appState.Services.DataProvider = new FakeDataProvider
        {
            Data = data ?? ProviderSets.AllData,
            ConversationKinds = kinds ?? ProviderSets.AllConversationKinds,
        };
        return appState;
    }

    private static DtoDialog Dialog(string id, string firstName, bool isBot = false, string? userName = null, int? messages = null) => new()
    {
        Id = id,
        MessagesCount = messages,
        Recipient = new DtoUser { Id = id, IsBot = isBot, FirstName = firstName, UserName = userName },
    };

    private static DtoChat Chat(string id, string title, int members = 0) => new() { Id = id, Title = title, MembersCount = members };

    private static DtoChannel Channel(string id, string title, string userName = "") => new() { Id = id, Title = title, Username = userName };
}
