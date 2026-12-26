using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class LengthHistogramsTests
{
    [Fact]
    public void Of_CountsTextMessagesByLength_AndEveryWordWrittenByItsLength()
    {
        // Arrange — "hi hi" counts "hi" twice; the forwarded line is not text.
        var cache = new MessagesCache(
        [
            TestMessages.Unattributed("hi hi", id: "1"),
            TestMessages.Unattributed("hello", id: "2"),
            TestMessages.Unattributed("forwarded words", isForwarded: true, id: "3"),
        ]);

        // Act
        var lengths = cache.Lengths;

        // Assert
        lengths.MessagesCount.Should().Be(2);
        lengths.MessageLengths.Should().Equal(new Dictionary<int, int> { [5] = 2 });
        lengths.WordsCount.Should().Be(3);
        lengths.WordLengths.Should().Equal(new Dictionary<int, int> { [2] = 2, [5] = 1 });
        lengths.MessagesByLength().Should().Equal(0, 0, 0, 0, 0, 2);
    }

    [Fact]
    public void Statistics_FollowTheHistogramsConventions()
    {
        // Arrange — message lengths 1, 3, 3, 8; word lengths 2 (×3) and 4.
        var lengths = new LengthHistograms(
            new Dictionary<int, int> { [3] = 2, [1] = 1, [8] = 1 }, 4,
            new Dictionary<int, int> { [4] = 1, [2] = 3 }, 4);

        // Assert
        lengths.ModeMessageLength.Should().Be(3);
        lengths.MedianMessageLength.Should().Be(3);
        lengths.ModeWordLength.Should().Be(2);
        lengths.MedianWordLength.Should().Be(2);
        lengths.MeanWordLength.Should().Be(2.5);
    }

    [Fact]
    public void Statistics_ModeTieGoesToTheLengthThatAppearedFirst()
    {
        // Arrange
        var lengths = new LengthHistograms(new Dictionary<int, int> { [7] = 1, [2] = 1 }, 2, new Dictionary<int, int> { [6] = 2, [3] = 2 }, 4);

        // Assert
        lengths.ModeMessageLength.Should().Be(7);
        lengths.ModeWordLength.Should().Be(6);
    }

    [Fact]
    public void Statistics_WithoutTextOrWords_AreNull()
    {
        // Act
        var lengths = new MessagesCache([]).Lengths;

        // Assert
        lengths.ModeMessageLength.Should().BeNull();
        lengths.MedianMessageLength.Should().BeNull();
        lengths.ModeWordLength.Should().BeNull();
        lengths.MedianWordLength.Should().BeNull();
        lengths.MeanWordLength.Should().BeNull();
        lengths.MessagesByLength().Should().BeEmpty();
    }
}
