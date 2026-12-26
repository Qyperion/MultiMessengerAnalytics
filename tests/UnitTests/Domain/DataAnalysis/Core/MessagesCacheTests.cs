using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class MessagesCacheTests
{
    [Fact]
    public void EmptyMessages_DoesNotThrowAndCreatesEmptyCache()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var cache = new MessagesCache(messages);

        // Assert
        cache.AllMessages.Should().BeEmpty();
        cache.MessagesWithText.Should().BeEmpty();
        cache.WordCounts.Should().BeEmpty();
        cache.TotalWordsCount.Should().Be(0);
        cache.TextFacts.Should().BeEmpty();
    }

    [Fact]
    public void AllMessages_PreservesInputCountAndOrder()
    {
        // Arrange
        var messages = new List<Message>
        {
            TestMessages.Unattributed("first", id: "1"),
            TestMessages.Unattributed("second", id: "2"),
            TestMessages.Unattributed("third", id: "3")
        };

        // Act
        var cache = new MessagesCache(messages);

        // Assert
        cache.AllMessages.Should().HaveCount(3);
        cache.AllMessages.Select(message => message.MessageId).Should().ContainInOrder("1", "2", "3");
    }

    [Fact]
    public void MessagesWithText_FiltersForwardedEmptyWhitespaceAndNullTextMessages()
    {
        // Arrange
        var textMessage = TestMessages.Unattributed("hello", id: "1");
        var messages = new[]
        {
            textMessage,
            TestMessages.Unattributed("forwarded", isForwarded: true, id: "2"),
            TestMessages.Unattributed(string.Empty, id: "3"),
            TestMessages.Unattributed(" ", id: "4"),
            TestMessages.Unattributed(null, id: "5")
        };

        // Act
        var cache = new MessagesCache(messages);

        // Assert
        cache.MessagesWithText.Should().ContainSingle().Which.Should().BeSameAs(textMessage);
    }

    [Fact]
    public void WordCounts_AreCalculatedLazilyFromMessagesWithText()
    {
        // Arrange
        var messages = new[]
        {
            TestMessages.Unattributed("Hello, HELLO world!", id: "1"),
            TestMessages.Unattributed("Forwarded words should be ignored", isForwarded: true, id: "2"),
            TestMessages.Unattributed(string.Empty, id: "3")
        };

        // Act
        var cache = new MessagesCache(messages);

        // Assert
        cache.TotalWordsCount.Should().Be(3);
        cache.WordCounts.Should().ContainKey("hello").WhoseValue.Should().Be(2);
        cache.WordCounts.Should().ContainKey("world").WhoseValue.Should().Be(1);
        cache.WordCounts.Should().NotContainKey("forwarded");
    }

    [Fact]
    public void TextFacts_HoldTheLinksOfMessagesWithTextOnly()
    {
        // Arrange
        var messageWithLink = TestMessages.Unattributed("Visit https://example.com now", id: "1");
        var messages = new[]
        {
            messageWithLink,
            TestMessages.Unattributed("https://ignored.com", isForwarded: true, id: "2"),
            TestMessages.Unattributed(string.Empty, id: "3")
        };

        // Act
        var cache = new MessagesCache(messages);

        // Assert
        cache.TextFacts.Should().ContainSingle();
        cache.TextFacts[0].Message.Should().BeSameAs(messageWithLink);
        cache.TextFacts[0].TextLinks.Links.Should().ContainSingle();
        cache.TextFacts[0].TextLinks.TextWithoutLinks.Should().Be("Visit  now");
    }

    [Fact]
    public void NullOptionalMessageProperties_DoNotBreakCacheOrLazyCollections()
    {
        // Arrange
        var messages = new[]
        {
            new Message
            {
                MessageId = "1",
                Date = new DateTime(2024, 1, 1, 10, 0, 0),
                Text = null,
                Media = null!,
                Call = null!,
                Reactions = null!
            }
        };

        // Act
        var cache = new MessagesCache(messages);
        Action accessLazyProperties = () =>
        {
            _ = cache.WordCounts;
            _ = cache.TotalWordsCount;
        };

        // Assert
        cache.AllMessages.Should().HaveCount(1);
        cache.MessagesWithText.Should().BeEmpty();
        accessLazyProperties.Should().NotThrow();
    }
}
