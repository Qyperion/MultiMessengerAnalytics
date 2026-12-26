using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Models.Utility;

public class PersonNameTests
{
    [Theory]
    [InlineData("John", "Doe", "John Doe")]
    [InlineData("John", "", "John")]
    [InlineData("", "Doe", "Doe")]
    [InlineData(null, "Doe", "Doe")]
    [InlineData("John", null, "John")]
    [InlineData("", "", "")]
    [InlineData(null, null, "")]
    public void Join_SeparatesOnlyThePartsTheAccountHas(string? firstName, string? lastName, string expected)
    {
        // Act & Assert
        PersonName.Join(firstName, lastName).Should().Be(expected);
    }

    [Fact]
    public void DtoUserFullName_WithOnlyALastName_HasNoLeadingSpace()
    {
        // Arrange
        var user = new DtoUser { Id = "1", FirstName = string.Empty, LastName = "Doe" };

        // Act & Assert
        user.FullName.Should().Be("Doe");
    }
}
