using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.MetaExport.Mapping;

public class MetaTimeOrderTests
{
    [Fact]
    public void OldestFirst_MessagesInTimeOrder_ReturnsTheSameList()
    {
        // Arrange
        List<(string Id, long TimestampMs)> messages = [("a", 1), ("b", 2), ("c", 2), ("d", 5)];

        // Act
        var ordered = MetaTimeOrder.OldestFirst(messages, message => message.TimestampMs);

        // Assert
        ordered.Should().BeSameAs(messages);
    }

    [Fact]
    public void OldestFirst_MessagesOutOfOrder_SortsByTimeKeepingTheOrderOfEqualTimes()
    {
        // Arrange
        List<(string Id, long TimestampMs)> messages = [("a", 3), ("b", 1), ("c", 3), ("d", 1), ("e", 2)];

        // Act
        var ordered = MetaTimeOrder.OldestFirst(messages, message => message.TimestampMs);

        // Assert
        ordered.Select(message => message.Id).Should().Equal("b", "d", "e", "a", "c");
        messages.Select(message => message.Id).Should().Equal("a", "b", "c", "d", "e");
    }
}
