using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class ExportUsersTests
{
    [Fact]
    public void OfDisplayName_PutsTheFirstWordInTheFirstName_SoTheTwoJoinBack()
    {
        // Act
        var user = ExportUsers.OfDisplayName("7", "  Daria van Stone ");

        // Assert
        user.Should().BeEquivalentTo(new { FirstName = "Daria", LastName = "van Stone", UserName = string.Empty, IsBot = false });
        user.Id.Id.Should().Be("7");
        user.FullName.Should().Be("Daria van Stone");
    }

    [Theory]
    [InlineData("Daria", "Daria", "")]
    [InlineData("Daria   Stone", "Daria", "Stone")]
    [InlineData(null, "", "")]
    public void OfDisplayName_OneWordOrNone_LeavesTheLastNameEmpty(string? displayName, string firstName, string lastName)
    {
        // Act
        var user = ExportUsers.OfDisplayName("7", displayName);

        // Assert
        user.FirstName.Should().Be(firstName);
        user.LastName.Should().Be(lastName);
    }
}
