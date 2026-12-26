using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services.Diagnostics;

public class FloodWaitTests
{
    [Theory]
    [InlineData("FLOOD_WAIT_42", 42)]
    [InlineData("RPC error: FLOOD_WAIT_7 occurred", 7)]
    [InlineData("messages.GetHistory raised FLOOD_WAIT_120", 120)]
    [InlineData("FLOOD_WAIT_42abc", 42)]
    [InlineData("rpc error flood_wait_15 seen", 15)]
    public void ParseSeconds_ReadsSeconds(string message, int expected)
    {
        // Act & Assert
        FloodWait.ParseSeconds(message).Should().Be(expected);
    }

    [Theory]
    [InlineData("no flood here")]
    [InlineData("FLOOD_WAIT_")]
    [InlineData("FLOOD_WAIT")]
    [InlineData(null)]
    [InlineData("")]
    public void ParseSeconds_WithoutSeconds_ReturnsNull(string? message)
    {
        // Act & Assert
        FloodWait.ParseSeconds(message).Should().BeNull();
    }

    [Fact]
    public void Format_RoundTripsThroughParseSeconds()
    {
        // Act
        var formatted = FloodWait.Format(30);

        // Assert
        formatted.Should().Be("FLOOD_WAIT_30");
        FloodWait.ParseSeconds(formatted).Should().Be(30);
    }

    [Fact]
    public void SecondsIn_StatedWaitWinsOverThePlaceholderMessage()
    {
        // Act & Assert
        FloodWait.SecondsIn(new RpcException(420, "FLOOD_WAIT_X", 42), current => (current as RpcException)?.X)
            .Should().Be(42);
    }

    [Fact]
    public void SecondsIn_NonPositiveStatedWait_FallsBackToTheMessage()
    {
        // Act & Assert
        FloodWait.SecondsIn(new Exception("FLOOD_WAIT_9"), _ => 0).Should().Be(9);
    }

    [Fact]
    public void SecondsIn_ReadsTheFirstFloodWaitAlongTheInnerChain()
    {
        // Arrange
        var exception = new Exception("outer", new Exception("FLOOD_WAIT_7", new Exception("FLOOD_WAIT_3")));

        // Act & Assert
        FloodWait.SecondsIn(exception, _ => null).Should().Be(7);
    }

    [Fact]
    public void SecondsIn_SkipsExceptionsThatDoNotMentionAFloodWait()
    {
        // Arrange
        var exception = new RpcException(400, "PHONE_CODE_INVALID", 5);

        // Act & Assert
        FloodWait.SecondsIn(exception, current => (current as RpcException)?.X).Should().BeNull();
    }
}
