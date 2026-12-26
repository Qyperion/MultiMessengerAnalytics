using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Navigation;

public class ConversationListsTests
{
    [Fact]
    public void Holds_ADialogInTheListOfItsRecipient_AndOneWithoutARecipientInNeither()
    {
        // Arrange
        var person = new DtoDialog { Id = "1", Recipient = new DtoUser { IsBot = false } };
        var bot = new DtoDialog { Id = "2", Recipient = new DtoUser { IsBot = true } };
        var nobody = new DtoDialog { Id = "3" };

        // Act & Assert
        new[] { person, bot, nobody }.Select(ConversationLists.PrivateChats.Holds).Should().Equal(true, false, false);
        new[] { person, bot, nobody }.Select(ConversationLists.Bots.Holds).Should().Equal(false, true, false);
        ConversationLists.Groups.Holds(person).Should().BeFalse();
    }

    [Fact]
    public void Shown_KeepsTheMenuOrder_OfTheKindsTheMessengerHas()
    {
        // Act
        var shown = ConversationLists.Shown(kind => kind != ConversationKinds.Groups);

        // Assert
        shown.Should().Equal(ConversationLists.PrivateChats, ConversationLists.Bots, ConversationLists.Channels);
    }

    [Fact]
    public void AvatarIcon_OfABotIsAPerson_AndOfAGroupNotItsMenuIcon()
    {
        // Act
        var icons = ConversationLists.Shown().Select(list => list.AvatarIcon);

        // Assert
        icons.Should().Equal("user", "user", "team", "notification");
    }

    [Fact]
    public void Of_AGlobalScope_IsTheListItsChatsComeFrom()
    {
        // Act & Assert
        ConversationLists.Of(DialogKind.Private).Should().Be(ConversationLists.PrivateChats);
        ConversationLists.Of(DialogKind.Group).Should().Be(ConversationLists.Groups);
    }
}
