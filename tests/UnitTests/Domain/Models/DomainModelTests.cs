using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.Models;

public class DomainModelTests
{
    [Fact]
    public void Message_GetHashCode_NullMessageId_DoesNotThrow()
    {
        // Arrange
        var set = new HashSet<Message>();

        // Act
        Action act = () => set.Add(new Message());

        // Assert
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("Cher", "", "Cher")]
    [InlineData("John", "Doe", "John Doe")]
    [InlineData("X", "Y Z", "X Y Z")]
    [InlineData("", "", "")]
    public void User_FullName_ReturnsFirstAndLastName(string firstName, string lastName, string expectedFullName)
    {
        // Arrange
        var user = new User { FirstName = firstName, LastName = lastName };

        // Act
        var fullName = user.FullName;

        // Assert
        fullName.Should().Be(expectedFullName);
    }

    [Fact]
    public void User_FullName_NullLastName_ReturnsFirstNameOnly()
    {
        // Arrange
        var user = new User { FirstName = "Cher", LastName = null! };

        // Act
        var fullName = user.FullName;

        // Assert
        fullName.Should().Be("Cher");
    }

    [Fact]
    public void User_FullName_EmptyName_FallsBackToId()
    {
        // Arrange
        var user = new User { Id = TestPeople.NamelessMemberId, FirstName = string.Empty, LastName = string.Empty };

        // Act
        var fullName = user.FullName;

        // Assert
        fullName.Should().Be(TestPeople.NamelessMemberId);
    }

    [Theory]
    [InlineData(6, 5, "world")]
    [InlineData(0, 11, "hello world")]
    [InlineData(6, 6, null)]
    [InlineData(-1, 3, null)]
    [InlineData(2, 0, null)]
    [InlineData(int.MaxValue, 2, null)]
    public void TextEntity_SliceOf_CutsTheSpanOrSkipsOneThatDoesNotFit(int offset, int length, string? expected)
    {
        // Arrange
        var entity = new TextEntity { Offset = offset, Length = length };

        // Act + Assert
        entity.SliceOf("hello world").Should().Be(expected);
        entity.SliceOf(null).Should().BeNull();
    }
}
