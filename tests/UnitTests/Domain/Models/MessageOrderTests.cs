using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.Models;

public class MessageOrderTests
{
    private static readonly DateTime Second = new(2026, 1, 10, 12, 0, 0);

    [Fact]
    public void InSentOrder_GoesByTheDateFirst_WhateverTheIds()
    {
        // Arrange
        Message[] messages = [Message("1", Second.AddSeconds(1)), Message("2", Second)];

        // Act
        var ordered = messages.InSentOrder();

        // Assert
        ordered.Select(message => message.MessageId).Should().Equal("2", "1");
    }

    [Fact]
    public void InSentOrder_WithinOneSecond_GoesByTheIdAsANumber()
    {
        // Arrange
        Message[] newestFirst = [Message("100", Second), Message("10", Second), Message("9", Second), Message("-999", Second), Message("-1000", Second)];

        // Act
        var ordered = newestFirst.InSentOrder();

        // Assert
        ordered.Select(message => message.MessageId).Should().Equal("-1000", "-999", "9", "10", "100");
    }

    [Fact]
    public void InSentOrder_WithinOneSecond_PutsAnIdThatIsNoNumberAfterTheNumbers_AndThoseAsText()
    {
        // Arrange
        Message[] messages = [Message("b", Second), Message("20", Second), Message("a", Second), Message("3", Second)];

        // Act
        var ordered = messages.InSentOrder();

        // Assert
        ordered.Select(message => message.MessageId).Should().Equal("3", "20", "a", "b");
    }

    [Fact]
    public void Sent_TakesTheLastOfOneSecond_AsTheNewest()
    {
        // Arrange
        Message[] messages = [Message("7", Second.AddSeconds(-1)), Message("8", Second), Message("9", Second)];

        // Act
        var newest = messages.Max(MessageOrder.Sent);
        var oldest = messages.Reverse().Min(MessageOrder.Sent);

        // Assert
        newest!.MessageId.Should().Be("9");
        oldest!.MessageId.Should().Be("7");
    }

    private static Message Message(string id, DateTime date) => new() { MessageId = id, FromId = "u1", Date = date };
}
