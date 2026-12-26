using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class DialogTableRowViewModelTests
{
    [Fact]
    public void Constructor_WithRecipient_MapsDisplayFieldsAndCounts()
    {
        // Arrange
        var dialog = new DtoDialog
        {
            Id = "dialog-1",
            MessagesCount = 42,
            Recipient = new DtoUser
            {
                FirstName = "Ada",
                LastName = "Lovelace",
                UserName = "ada",
                Phone = "+123",
                Photo = new DtoPhoto { PhotoSrc = "ada.png" },
            },
        };

        // Act
        var row = new DialogTableRowViewModel(dialog, TestPeople.OwnerId);

        // Assert
        row.Id.Should().Be(dialog.Id);
        row.ConversationId.Should().Be("dialog-1");
        row.Name.Should().Be("Ada Lovelace");
        row.UserName.Should().Be("ada");
        row.Phone.Should().Be("+123");
        row.PhotoSrc.Should().Be("ada.png");
        row.MessagesCount.Should().Be(42);
    }

    [Theory]
    [InlineData(null, 42)]
    [InlineData(2, 40)]
    public void MessagesCount_IsThePeoplesMessages_WhereTheProviderTellsItsServiceMessagesApart(int? serviceMessages, int shown)
    {
        // Arrange
        var dialog = new DtoDialog { Id = "dialog-1", MessagesCount = 42, ServiceMessagesCount = serviceMessages };
        var group = new DtoChat { Id = "group-1", MessagesCount = 42, ServiceMessagesCount = serviceMessages };

        // Act
        var dialogRow = new DialogTableRowViewModel(dialog, TestPeople.OwnerId);
        var groupRow = new GroupTableRowViewModel(group);

        // Assert
        dialogRow.MessagesCount.Should().Be(shown);
        groupRow.MessagesCount.Should().Be(shown);
        dialog.MessagesCount.Should().Be(42, "loading pages by every row the chat holds");
    }

    [Fact]
    public void Constructor_WithANamelessRecipient_WritesItsIdOut()
    {
        // Arrange
        var dialog = new DtoDialog
        {
            Id = TestPeople.NamelessMemberId,
            Recipient = new DtoUser { Id = TestPeople.NamelessMemberId },
        };

        // Act
        var row = new DialogTableRowViewModel(dialog, TestPeople.OwnerId);

        // Assert
        row.Name.Should().Be($"No name · {TestPeople.NamelessMemberId}");
    }

    [Theory]
    [InlineData(null, "No name · 4004")]
    [InlineData("", "No name · 4004")]
    [InlineData("Book swap", "Book swap")]
    public void GroupAndChannelRows_WithoutATitle_WriteTheirIdOut(string? title, string shown)
    {
        // Arrange: a cached DTO skips its constructor, so a title never written reads null.
        var group = new DtoChat { Id = "4004", Title = title! };
        var channel = new DtoChannel { Id = "4004", Title = title! };

        // Act
        var groupRow = new GroupTableRowViewModel(group);
        var channelRow = new ChannelTableRowViewModel(channel);

        // Assert
        groupRow.Name.Should().Be(shown);
        channelRow.Name.Should().Be(shown);
    }

    [Fact]
    public void Constructor_ForTheChatWithOneself_NamesItSavedMessages_WithoutTheOwnersPhoto()
    {
        // Arrange
        var dialog = new DtoDialog
        {
            Id = TestPeople.OwnerId,
            Recipient = new DtoUser
            {
                Id = TestPeople.OwnerId,
                FirstName = "Ada",
                UserName = "ada",
                Photo = new DtoPhoto { PhotoSrc = "ada.png" },
            },
        };

        // Act
        var row = new DialogTableRowViewModel(dialog, TestPeople.OwnerId);

        // Assert
        row.IsSavedMessages.Should().BeTrue();
        row.Name.Should().Be("Saved Messages");
        row.PhotoSrc.Should().BeNull();
        row.UserName.Should().Be("ada");
    }

    [Fact]
    public void Constructor_WithMissingRecipient_UsesEmptyDisplayFields()
    {
        // Arrange
        var dialog = new DtoDialog
        {
            Id = "dialog-1",
            Recipient = null,
        };

        // Act
        var row = new DialogTableRowViewModel(dialog, TestPeople.OwnerId);

        // Assert
        row.ConversationId.Should().Be("dialog-1");
        row.PhotoSrc.Should().BeNull();
        row.Name.Should().BeEmpty();
        row.UserName.Should().BeEmpty();
        row.Phone.Should().BeEmpty();
        row.MessagesCount.Should().BeNull();
    }

    [Fact]
    public void Constructor_WithMissingDialogId_UsesEmptyDialogIdString()
    {
        // Arrange
        var dialog = new DtoDialog
        {
            Id = null!,
            Recipient = new DtoUser { FirstName = "Ada" },
        };

        // Act
        var row = new DialogTableRowViewModel(dialog, TestPeople.OwnerId);

        // Assert
        row.Id.Should().BeNull();
        row.ConversationId.Should().BeEmpty();
    }
}
