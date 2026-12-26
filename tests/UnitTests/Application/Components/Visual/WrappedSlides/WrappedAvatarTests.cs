using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.WrappedSlides;

public class WrappedAvatarTests
{
    private const string Color = "#722ed1";

    [Theory]
    [InlineData("Ada Byron Lovelace", "AB")]
    [InlineData("+380 Ada", "A")]
    public void Of_TakesUpToTwoInitials(string name, string initials)
    {
        // Act
        var avatar = WrappedAvatar.Of(name, Color);

        // Assert
        avatar.Initials.Should().Be(initials);
        avatar.Color.Should().Be(Color);
    }

    [Theory]
    [InlineData("+380509990002")]
    [InlineData("007 42")]
    public void Of_ANameOfNoLetters_HasNoInitials(string name)
    {
        // Act
        var avatar = WrappedAvatar.Of(name, Color);

        // Assert
        avatar.Initials.Should().BeEmpty();
    }
}
