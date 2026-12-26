using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Models;

using TL;

using Xunit;

using DomainUser = MultiMessengerAnalytics.Domain.Models.User;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class UserMappingExtensionsTests
{
    [Fact]
    public void ToDtoUser_NullUser_ReturnsNull()
    {
        // Arrange
        User? user = null;

        // Act
        var dto = user.ToDtoUser();

        // Assert
        dto.Should().BeNull();
    }

    [Fact]
    public void ToGroupPerson_CallsADeletedAccountAsTheAnalysisDoes_WhereAChatOfItsOwnKeepsItNameless()
    {
        // Arrange — Telegram gives a deleted account no name.
        var deleted = new User { id = 332, flags = User.Flags.deleted };
        var alive = new User { id = 7, first_name = "Ada", last_name = "Lovelace" };

        // Act & Assert
        deleted.ToGroupPerson()!.FullName.Should().Be(DomainUser.DeletedAccountName);
        deleted.ToGroupPerson()!.Id.Id.Should().Be("332");
        deleted.ToDtoUser()!.FullName.Should().BeEmpty();
        alive.ToGroupPerson().Should().Be(alive.ToDtoUser());
    }

    [Fact]
    public void ToDtoUser_User_MapsScalarFieldsAndPhotoLocation()
    {
        // Arrange
        var user = new User
        {
            id = 123,
            access_hash = 456,
            first_name = "Ada",
            last_name = "Lovelace",
            phone = "555",
            photo = new UserProfilePhoto(),
            flags = User.Flags.bot,
        };

        // Act
        var dto = user.ToDtoUser()!;

        // Assert
        dto.Id.ToString().Should().Be("123");
        dto.AccessHash.Should().Be("456");
        dto.FirstName.Should().Be("Ada");
        dto.LastName.Should().Be("Lovelace");
        dto.Phone.Should().Be("555");
        dto.IsBot.Should().BeTrue();
        dto.Photo!.PhotoLocation.Should().BeOfType<WTelegramPhotoLocation>();
    }

    [Fact]
    public void ToUserProfilePhotoDto_NullPhoto_ReturnsNull()
    {
        // Arrange
        UserProfilePhoto? photo = null;

        // Act
        var dto = photo.ToUserProfilePhotoDto(0, 0);

        // Assert
        dto.Should().BeNull();
    }

    [Fact]
    public void ToUserProfilePhotoDto_ProfilePhoto_StoresWTelegramLocation()
    {
        // Arrange
        var photo = new UserProfilePhoto();

        // Act
        var dto = photo.ToUserProfilePhotoDto(123, 456)!;

        // Assert
        dto.PhotoLocation.Should().BeOfType<WTelegramPhotoLocation>();
    }
}
