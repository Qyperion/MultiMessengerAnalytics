using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class WordsStatisticsEdgeCaseTests
{
    [Fact]
    public void WordsStatistics_MessagesWithEmojis_ShouldCountEmojisCorrectly()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "Hello 😀 world 😀 test 😎", Date = DateTime.Now },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.EmojisCounts.Should().NotBeEmpty();
        statistics.EmojisCounts.Should().Contain(e => e.Emoji == "😀" && e.Count == 2);
        statistics.EmojisCounts.Should().Contain(e => e.Emoji == "😎" && e.Count == 1);
    }

    [Fact]
    public void WordsStatistics_MessagesWithUnicodeSymbols_ShouldHandleCorrectly()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "Test ♤ ♧ ♡ ♢ symbols", Date = DateTime.Now },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.CharsCounts.Select(c => c.Symbol).Should().Equal("♤", "♧", "♡", "♢");
    }

    [Fact]
    public void Symbols_LeaveOutEmoji_WhichTheEmojiCount()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "Deal ♠ ♥ ☝ and ❤ — done", Date = DateTime.Now },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.CharsCounts.Select(c => c.Symbol).Should().Equal("—");
        statistics.EmojisCounts.Select(e => e.Emoji).Should().BeEquivalentTo("♠", "♥", "☝", "❤");
    }

    [Fact]
    public void Symbols_TakeALetterWithItsCombiningMark_AsALetter()
    {
        // Arrange — "й" and "ё" typed decomposed, a letter and its mark apart.
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "мои\u0306 е\u0308ж и\u0301?", Date = DateTime.Now },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.CharsCounts.Select(c => c.Symbol).Should().Equal("?");
    }

    [Fact]
    public void AJoinedEmoji_IsOneEmoji_AndNoneOfItsPartsIsASymbol()
    {
        // Arrange
        string personInLotus = "\U0001F9D8\u200D\u2640\uFE0F";
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = $"calm {personInLotus}!", Date = DateTime.Now },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.EmojisCounts.Should().ContainSingle().Which.Emoji.Should().Be(personInLotus);
        statistics.CharsCounts.Select(c => c.Symbol).Should().Equal("!");
    }

    [Fact]
    public void WordsStatistics_MessagesWithCyrillicText_ShouldCountWordsCorrectly()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "Привіт світ! Як справи?", Date = DateTime.Now },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.WordsCounts.Should().NotBeEmpty();
        statistics.WordsCounts.Should().Contain(w => w.Word == "привіт");
        statistics.WordsCounts.Should().Contain(w => w.Word == "світ");
    }

    [Fact]
    public void WordsStatistics_MixedCaseWords_ShouldBeCaseNormalized()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "Hello HELLO hello HeLLo", Date = DateTime.Now },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.WordsCounts.Should().HaveCount(1);
        statistics.WordsCounts.First().Word.Should().Be("hello");
        statistics.WordsCounts.First().Count.Should().Be(4);
    }

    [Fact]
    public void WordsStatistics_EmptyMessages_ShouldReturnEmptyStats()
    {
        // Arrange
        var messages = new List<Message>();

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.WordsCounts.Should().BeEmpty();
        statistics.EmojisCounts.Should().BeEmpty();
        statistics.CharsCounts.Should().BeEmpty();
    }

    [Fact]
    public void WordsStatistics_ForwardedMessages_ShouldBeExcluded()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "Original message", Date = DateTime.Now, IsForwarded = false },
            new() { MessageId = "2", Text = "Forwarded message", Date = DateTime.Now, IsForwarded = true },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.WordsCounts.Should().NotBeEmpty();
        statistics.WordsCounts.Should().Contain(w => w.Word == "original");
        statistics.WordsCounts.Should().NotContain(w => w.Word == "forwarded");
    }

    [Fact]
    public void WordsStatistics_Urls_ShouldNotBeTokenizedIntoWords()
    {
        // Arrange — a bare URL must be excluded from word stats, not split into host/path/query
        // fragments (http, newsdesk, science, nauka, html, ...), mirroring how it is excluded from sentences.
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "http://m.newsdesk.example.com.ua/science/nauka/12345678.html", Date = DateTime.Now },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.WordsCounts.Should().BeEmpty();
    }

    [Fact]
    public void WordsStatistics_TextAroundUrl_ShouldCountOnlyRealWords()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "Читай тут http://m.newsdesk.example.com.ua/science/nauka/12345678.html цікаво", Date = DateTime.Now },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.WordsCounts.Should().Contain(w => w.Word == "читай");
        statistics.WordsCounts.Should().Contain(w => w.Word == "тут");
        statistics.WordsCounts.Should().Contain(w => w.Word == "цікаво");
        statistics.WordsCounts.Should().NotContain(w => w.Word == "newsdesk");
        statistics.WordsCounts.Should().NotContain(w => w.Word == "science");
        statistics.WordsCounts.Should().NotContain(w => w.Word == "html");
    }

    [Fact]
    public void WordsStatistics_PunctuationSymbols_ShouldBeCountedInChars()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "Hello! How are you? Fine, thanks.", Date = DateTime.Now },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.CharsCounts.Should().Contain(c => c.Symbol == "!");
        statistics.CharsCounts.Should().Contain(c => c.Symbol == "?");
        statistics.CharsCounts.Should().Contain(c => c.Symbol == ",");
        statistics.CharsCounts.Should().Contain(c => c.Symbol == ".");
    }

    [Fact]
    public void WordsStatistics_CharsCounts_SkipLettersDigitsInvisiblesAndLinks_AndKeepFirstSeenOrderOnTies()
    {
        // Arrange — the emoji (♠ and ❤ among them), the zero-width space and the variation selector are not symbols; nor is anything in the link.
        var messages = new List<Message>
        {
            new() { MessageId = "1", Text = "Hi! «Так» — №5, €3? ♠♠ 😀​ ❤️", Date = new DateTime(2024, 1, 1) },
            new() { MessageId = "2", Text = "ok!! ♠ ,", Date = new DateTime(2024, 1, 2) },
            new() { MessageId = "3", Text = "see https://example.com/a?b=c&d=e here", Date = new DateTime(2024, 1, 3) },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.CharsCounts.Select(c => $"{c.Symbol}:{c.Count}").Should().Equal(
            "!:3", ",:2", "«:1", "»:1", "—:1", "№:1", "€:1", "?:1");
    }
}
