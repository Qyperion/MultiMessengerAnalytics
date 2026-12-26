using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class ExportIdsTests
{
    [Fact]
    public void OfNamesake_TheFirst_TakesTheIdOfTheName()
    {
        // Act
        var id = ExportIds.OfNamesake("Weekend hike", 1);

        // Assert
        id.Should().Be(ExportIds.Of("Weekend hike"));
    }

    [Fact]
    public void OfNamesake_EachOneAfter_TakesTheIdOfTheNameAndItsPlace()
    {
        // Act
        string[] ids = [ExportIds.OfNamesake("Weekend hike", 2), ExportIds.OfNamesake("Weekend hike", 3)];

        // Assert
        ids.Should().Equal(ExportIds.Of("Weekend hike\n2"), ExportIds.Of("Weekend hike\n3"));
    }
}
