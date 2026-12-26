using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class WordsByYearStatisticsTests
{
    [Fact]
    public void EmptyMessages_ReturnsNoYears()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new WordsByYearStatistics(new MessagesCache(messages));

        // Assert
        statistics.ByYear.Should().BeEmpty();
    }

    [Fact]
    public void TopWords_StartWithTheMostFrequentWordPerYear()
    {
        // Arrange
        var messages = new[]
        {
            Message(2023, "hello hello world"),
            Message(2024, "apple apple apple banana"),
        };

        // Act
        var statistics = new WordsByYearStatistics(new MessagesCache(messages));

        // Assert
        statistics.ByYear.Should().HaveCount(2);

        var year2023 = statistics.ByYear.Single(y => y.Year == 2023);
        year2023.TopWords[0].Word.Should().Be("hello");

        var year2024 = statistics.ByYear.Single(y => y.Year == 2024);
        year2024.TopWords[0].Word.Should().Be("apple");
        year2024.TopWords[0].Count.Should().Be(3);
    }

    [Fact]
    public void TopWords_KeepTheFullTopOfUncommonWords_WithTheCommonWordsAmongThem()
    {
        // Arrange
        var messages = new[]
        {
            Message(2024, "меня меня меня hello hello world"),
        };

        // Act
        var statistics = new WordsByYearStatistics(new MessagesCache(messages), topCount: 2);

        // Assert
        statistics.ByYear.Single().TopWords.Select(word => word.Word).Should().Equal("меня", "hello", "world");
        statistics.ByYear.Single().TopWords.WhereShown(showCommonWords: false, CommonWords.EveryLanguage).First().Word.Should().Be("hello");
    }

    [Fact]
    public void ShortWordsBelowMinLength_AreExcluded()
    {
        // Arrange — "ok" (2 chars) must not become the word of the year despite being most frequent.
        var messages = new[]
        {
            Message(2024, "ok ok ok ok hello hello"),
        };

        // Act
        var statistics = new WordsByYearStatistics(new MessagesCache(messages));

        // Assert
        statistics.ByYear.Single().TopWords[0].Word.Should().Be("hello");
        statistics.ByYear.Single().TopWords.Should().NotContain(w => w.Word == "ok");
    }

    [Fact]
    public void ThreeLetterWords_CanBeTheWordOfTheYear()
    {
        // Arrange
        var messages = new[]
        {
            Message(2024, "net net net hello hello"),
        };

        // Act
        var statistics = new WordsByYearStatistics(new MessagesCache(messages));

        // Assert
        statistics.ByYear.Single().TopWords[0].Word.Should().Be("net");
    }

    [Fact]
    public void Emojis_AreCountedPerYear()
    {
        // Arrange
        var messages = new[]
        {
            Message(2024, "great work 👍 👍"),
        };

        // Act
        var statistics = new WordsByYearStatistics(new MessagesCache(messages));

        // Assert
        var year2024 = statistics.ByYear.Single();
        year2024.TopEmojis.Should().ContainSingle();
        year2024.TopEmojis[0].Emoji.Should().Be("👍");
        year2024.TopEmojis[0].Count.Should().Be(2);
    }

    private static Message Message(int year, string text) => new()
    {
        MessageId = Guid.NewGuid().ToString(),
        FromId = "u1",
        Date = new DateTime(year, 6, 1, 10, 0, 0),
        Text = text,
    };
}
