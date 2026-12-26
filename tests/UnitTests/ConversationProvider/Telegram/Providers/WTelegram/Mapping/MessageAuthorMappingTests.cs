using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class MessageAuthorMappingTests
{
    [Fact]
    public void ToInputUser_AsksForThePersonAsTheirMessageInTheChatShowsThem()
    {
        // Arrange
        var chat = new InputPeerChat(42);

        // Act
        var inputUser = MessageAuthorMapping.ToInputUser(chat, 4242, "123456789");

        // Assert
        inputUser.Should().NotBeNull();
        inputUser!.peer.Should().BeSameAs(chat);
        inputUser.msg_id.Should().Be(4242);
        inputUser.user_id.Should().Be(123456789);
    }

    [Fact]
    public void ToInputUser_AnIdThatIsNotTelegrams_AsksForNoOne() =>
        MessageAuthorMapping.ToInputUser(new InputPeerChat(42), 1, "not-a-number").Should().BeNull();

    [Fact]
    public void Named_KeepsThePeopleTelegramNamed_CallsADeletedAccountSo_AndLeavesOutEmptyAnswers()
    {
        // Arrange
        UserBase[] users =
        [
            new User { id = 7, first_name = "Остап", last_name = "Вигаданий" },
            new User { id = 8, flags = User.Flags.deleted },
            new UserEmpty { id = 9 },
        ];

        // Act
        var named = MessageAuthorMapping.Named(users);

        // Assert
        named.Select(user => (user.Id.Id, user.FirstName, user.LastName)).Should().Equal(
            ("7", "Остап", "Вигаданий"),
            ("8", DtoUser.DeletedAccountName, ""));
    }

    [Fact]
    public void Named_NoAnswer_NamesNoOne()
    {
        // Act
        var named = MessageAuthorMapping.Named([]);

        // Assert
        named.Should().BeEmpty();
    }
}
