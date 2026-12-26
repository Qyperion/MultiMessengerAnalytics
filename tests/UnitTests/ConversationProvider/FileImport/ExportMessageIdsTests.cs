using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class ExportMessageIdsTests
{
    [Fact]
    public void Next_EachMoment_TakesItsMomentTimesAThousand()
    {
        // Arrange
        var ids = new ExportMessageIds();

        // Act
        long[] taken = [ids.Next(5), ids.Next(7), ids.Next(1_700_000_000_000)];

        // Assert
        taken.Should().Equal(5_000, 7_000, 1_700_000_000_000_000);
        ids.Last.Should().Be(1_700_000_000_000_000);
    }

    [Fact]
    public void Next_MessagesOfOneMoment_TakeTheIdsAfterItsOwnInTurn()
    {
        // Arrange
        var ids = new ExportMessageIds();

        // Act
        long[] taken = [ids.Next(5), ids.Next(5), ids.Next(5), ids.Next(6)];

        // Assert
        taken.Should().Equal(5_000, 5_001, 5_002, 6_000);
    }

    [Fact]
    public void Next_AMessageListedAfterALaterOne_TakesTheIdAfterTheChatsLast()
    {
        // Arrange
        var ids = new ExportMessageIds();

        // Act
        long[] taken = [ids.Next(5), ids.Next(3), ids.Next(5)];

        // Assert
        taken.Should().Equal(5_000, 5_001, 5_002);
    }

    [Fact]
    public void Last_BeforeTheFirstMessage_IsTheLeastId()
    {
        new ExportMessageIds().Last.Should().Be(long.MinValue);
    }

    [Fact]
    public void OfMoment_IsTheIdOfTheMomentsFirstMessage()
    {
        ExportMessageIds.OfMoment(1_715_636_551_000).Should().Be(1_715_636_551_000_000);
    }
}
