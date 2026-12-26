using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Models.Conversations;

public class ConversationDescriptorTests
{
    [Fact]
    public void FromDialog_BuildsPrivatePeerFromRecipient()
    {
        // Arrange
        var dialog = WorkflowTestFactory.Dialog("dialog-1");

        // Act
        var descriptor = ConversationDescriptor.FromDialog(dialog);

        // Assert
        descriptor.Kind.Should().Be(ConversationKind.Private);
        descriptor.Title.Should().Be(dialog.Recipient!.FullName);
        descriptor.Recipient.Should().BeSameAs(dialog.Recipient);
        descriptor.InputPeer.Should().BeEquivalentTo(new
        {
            Id = dialog.Recipient.Id.Id,
            PeerType = DtoInputPeerType.User,
            AccessHash = dialog.Recipient.AccessHash,
        });
    }

    [Fact]
    public void FromDialog_CountAndCursor_WriteThroughToSourceDialog()
    {
        // Arrange
        var dialog = WorkflowTestFactory.Dialog("dialog-1", messagesCount: 10);
        var descriptor = ConversationDescriptor.FromDialog(dialog);

        descriptor.MessagesCount = 42;

        // Act
        descriptor.LastMessageId = "9001";

        // Assert
        dialog.MessagesCount.Should().Be(42);
        dialog.LastMessageId.Should().Be("9001");

        dialog.MessagesCount = 7;
        descriptor.MessagesCount.Should().Be(7);
    }

    [Theory]
    [InlineData(ConversationKind.Private)]
    [InlineData(ConversationKind.Group)]
    [InlineData(ConversationKind.Channel)]
    public void LastMessageDate_WritesThroughToTheSource_ForEveryKind(ConversationKind kind)
    {
        // Arrange
        var loadedAt = new DateTime(2026, 10, 5, 18, 30, 0, DateTimeKind.Utc);
        IConversationSource source;
        ConversationDescriptor descriptor;
        switch (kind)
        {
            case ConversationKind.Group:
                var chat = WorkflowTestFactory.Chat();
                (source, descriptor) = (chat, ConversationDescriptor.FromChat(chat));
                break;
            case ConversationKind.Channel:
                var channel = WorkflowTestFactory.Channel();
                (source, descriptor) = (channel, ConversationDescriptor.FromChannel(channel));
                break;
            default:
                var dialog = WorkflowTestFactory.Dialog();
                (source, descriptor) = (dialog, ConversationDescriptor.FromDialog(dialog));
                break;
        }

        // Act
        descriptor.LastMessageDate = loadedAt;

        // Assert
        source.LastMessageDate.Should().Be(loadedAt);
    }

    [Fact]
    public void FromDialog_WithMissingRecipient_DoesNotThrow()
    {
        // Arrange
        var dialog = new DtoDialog { Id = "dialog-1", Recipient = null };

        // Act
        var act = () => ConversationDescriptor.FromDialog(dialog);

        // Assert
        act.Should().NotThrow();
        var descriptor = act();
        descriptor.Recipient.Should().BeNull();
        descriptor.Title.Should().BeNull();
        descriptor.InputPeer.Id.Should().BeNull();
    }

    [Fact]
    public void FromChat_CountAndCursor_WriteThroughToSourceChat()
    {
        // Arrange
        var chat = new DtoChat { Id = "chat-1", Title = "Group", MessagesCount = 10 };
        var descriptor = ConversationDescriptor.FromChat(chat);

        descriptor.MessagesCount = 42;

        // Act
        descriptor.LastMessageId = "9001";

        // Assert
        chat.MessagesCount.Should().Be(42);
        chat.LastMessageId.Should().Be("9001");
    }

    [Fact]
    public void FromChat_CountAndCursor_PersistAcrossFreshDescriptorsOverTheSameChat()
    {
        // The workflow rebuilds the descriptor on every step; a count lost with it would leave the group undownloaded.

        // Arrange
        var chat = new DtoChat { Id = "chat-1", Title = "Group" };

        ConversationDescriptor.FromChat(chat).MessagesCount = 1234;
        ConversationDescriptor.FromChat(chat).LastMessageId = "9001";

        // Act
        var rebuilt = ConversationDescriptor.FromChat(chat);

        // Assert
        rebuilt.MessagesCount.Should().Be(1234);
        rebuilt.LastMessageId.Should().Be("9001");
    }

    [Fact]
    public void FromChat_BuildsGroupPeerWithoutRecipientOrAccessHash()
    {
        // Arrange
        var chat = new DtoChat
        {
            Id = "chat-7",
            Title = "Project group",
            MembersCount = 12,
            Photo = new DtoPhoto(),
        };

        // Act
        var descriptor = ConversationDescriptor.FromChat(chat);

        // Assert
        descriptor.Kind.Should().Be(ConversationKind.Group);
        descriptor.Title.Should().Be("Project group");
        descriptor.Recipient.Should().BeNull();
        descriptor.Photo.Should().BeSameAs(chat.Photo);
        descriptor.InputPeer.Should().BeEquivalentTo(new
        {
            Id = "chat-7",
            PeerType = DtoInputPeerType.Chat,
            AccessHash = (string?)null,
        });
    }
}
