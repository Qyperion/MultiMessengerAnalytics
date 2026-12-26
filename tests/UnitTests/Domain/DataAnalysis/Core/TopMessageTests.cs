using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class TopMessageTests
{
    private static readonly DateTime Noon = new(2024, 5, 1, 12, 0, 0);

    [Fact]
    public void Of_PicksTheGreatestValue()
    {
        // Arrange
        var messages = new[]
        {
            TestMessages.Text("1", "u1", Noon, "short"),
            TestMessages.Text("2", "u1", Noon.AddMinutes(1), "the longest one"),
            TestMessages.Text("3", "u2", Noon.AddMinutes(2), "medium"),
        };

        // Act
        var top = TopMessage.Of(messages, message => message.Text!.Length);

        // Assert
        top.Should().NotBeNull();
        top!.Value.Message.MessageId.Should().Be("2");
        top.Value.Value.Should().Be(15);
    }

    [Fact]
    public void Of_TieGoesToTheEarlierMessageWhateverTheOrder()
    {
        // Arrange
        var messages = new[]
        {
            TestMessages.Text("7", "u1", Noon.AddHours(2), "same"),
            TestMessages.Text("8", "u2", Noon, "same"),
            TestMessages.Text("9", "u1", Noon.AddHours(1), "same"),
        };

        // Act
        var top = TopMessage.Of(messages, message => message.Text!.Length);

        // Assert
        top!.Value.Message.MessageId.Should().Be("8");
    }

    [Fact]
    public void Of_TieAtTheSameTimeGoesToTheOrdinallyFirstId()
    {
        // Arrange
        var messages = new[]
        {
            TestMessages.Text("b", "u1", Noon, "same"),
            TestMessages.Text("B", "u2", Noon, "same"),
            TestMessages.Text("a", "u1", Noon, "same"),
        };

        // Act
        var top = TopMessage.Of(messages, message => message.Text!.Length);

        // Assert
        top!.Value.Message.MessageId.Should().Be("B");
    }

    [Fact]
    public void Of_NoPositiveValue_IsNull()
    {
        // Arrange
        var messages = new[] { TestMessages.Text("1", "u1", Noon), TestMessages.Text("2", "u2", Noon.AddMinutes(1)) };

        // Act
        var top = TopMessage.Of(messages, message => message.ReactionsCount);

        // Assert
        top.Should().BeNull();
    }

    [Fact]
    public void LongestText_LeavesAForwardedMessageOut()
    {
        // Arrange
        var forwarded = TestMessages.Text("1", "u1", Noon, "a forwarded message, the longest of all");
        forwarded.IsForwarded = true;
        var messages = new[] { forwarded, TestMessages.Text("2", "u2", Noon.AddMinutes(1), "own words") };

        // Act
        var longest = TopMessage.LongestText(messages);

        // Assert
        longest.Should().NotBeNull();
        longest!.Value.Message.MessageId.Should().Be("2");
        longest.Value.Value.Should().Be(9);
    }
}
