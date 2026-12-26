using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class ListedChatNamesTests
{
    private static ConversationDescriptor Listed(string id, string? partnerName) =>
        ConversationDescriptor.FromDialog(new DtoDialog
        {
            Id = id,
            Recipient = partnerName is null ? null : new DtoUser { Id = id, FirstName = partnerName },
        });

    private static ConversationDescriptor ListedGroup(string id, string title) =>
        ConversationDescriptor.FromChat(new DtoChat { Id = id, Title = title });

    private static ChatSummary Stored(string id, string name, DialogKind kind = DialogKind.Private) =>
        Summaries.Chat(id, kind: kind) with { Name = name };

    [Fact]
    public void ASummarizedChat_GoesByItsNameInTheChatList()
    {
        // Arrange
        var names = new ListedChatNames([Listed("a", "Bea"), ListedGroup("g", "New team")], TestPeople.OwnerId);

        // Act & Assert
        names.Renamed(Stored("a", "Ada")).Name.Should().Be("Bea");
        names.Renamed(Stored("g", "Team", DialogKind.Group)).Name.Should().Be("New team");
    }

    [Fact]
    public void AChatTheListDoesNotHold_KeepsItsStoredName()
    {
        // Arrange
        var names = new ListedChatNames([Listed("b", "Bea")], TestPeople.OwnerId);
        var summary = Stored("a", "Ada");

        // Act & Assert
        names.Renamed(summary).Should().BeSameAs(summary);
    }

    [Fact]
    public void AListedChatWithoutAName_KeepsItsStoredName()
    {
        // Arrange
        var names = new ListedChatNames([Listed("a", partnerName: null)], TestPeople.OwnerId);
        var summary = Stored("a", "Ada");

        // Act & Assert
        names.Renamed(summary).Should().BeSameAs(summary);
    }

    [Fact]
    public void AChatNamedAsInTheList_StaysTheSameSummary()
    {
        // Arrange
        var names = new ListedChatNames([Listed("a", "Ada")], TestPeople.OwnerId);
        var summary = Stored("a", "Ada");

        // Act & Assert
        names.Renamed(summary).Should().BeSameAs(summary);
    }

    [Theory]
    [InlineData(ProviderProfile.DefaultOwnChatName)]
    [InlineData("Your own chat")]
    public void TheChatWithOneself_GoesByTheMessengersName_WhateverTheListCallsIt(string ownChatName)
    {
        // Arrange
        var names = new ListedChatNames([Listed(TestPeople.OwnerId, "Ada")], TestPeople.OwnerId, ownChatName);

        // Act & Assert
        names.Renamed(Stored(TestPeople.OwnerId, "Ada")).Name.Should().Be(ownChatName);
    }

    [Fact]
    public void OnlyThePrivateChatWithOneself_TakesTheMessengersName()
    {
        // Arrange
        var names = new ListedChatNames([], TestPeople.OwnerId);
        var partner = Stored(TestPeople.PartnerId, "Pat");
        var group = Stored(TestPeople.OwnerId, "Team", DialogKind.Group);

        // Act & Assert
        names.Renamed(Stored(TestPeople.OwnerId, "Ada")).Name.Should().Be(ProviderProfile.DefaultOwnChatName);
        names.Renamed(partner).Should().BeSameAs(partner);
        names.Renamed(group).Should().BeSameAs(group);
    }

    [Fact]
    public void APrivateChatAndAGroupOfOneId_EachGoByItsOwnListedName()
    {
        // Arrange
        var names = new ListedChatNames([Listed("7", "Pat"), ListedGroup("7", "Team")], TestPeople.OwnerId);

        // Act & Assert
        names.Renamed(Stored("7", "Old")).Name.Should().Be("Pat");
        names.Renamed(Stored("7", "Old", DialogKind.Group)).Name.Should().Be("Team");
    }

    [Fact]
    public void AGroupRenamedInTheList_IsNamedSoAmongTheGroupsInCommon()
    {
        // Arrange
        var group = Stored("g", "Team", DialogKind.Group) with
        {
            Authors = [new ChatSummaryAuthor { Id = TestPeople.PartnerId, Name = "Pat", MessagesCount = 5 }],
        };
        var names = new ListedChatNames([ListedGroup("g", "New team")], TestPeople.OwnerId);

        // Act
        var common = new GroupsInCommon([names.Renamed(group)], TestPeople.OwnerId);

        // Assert
        common.With(TestPeople.PartnerId).Select(shared => shared.Group.Name).Should().Equal("New team");
    }
}
