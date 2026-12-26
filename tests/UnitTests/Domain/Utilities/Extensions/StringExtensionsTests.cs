using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.Utilities.Extensions;

public class StringExtensionsTests
{
    [Theory]
    [InlineData("привет - как дела")]
    [InlineData("привет -- как дела")]
    [InlineData("привет — как дела")]
    [InlineData("привет – как дела")]
    [InlineData("привет ' как дела")]
    [InlineData("привет -'- как дела")]
    [InlineData("привет \u2019 как дела")]
    [InlineData("привет \u02BC как дела")]
    public void GetWords_PunctuationBetweenWords_IsNotAWord(string text)
    {
        // Act & Assert
        text.GetWords().Should().Equal("привет", "как", "дела");
    }

    [Theory]
    [InlineData("-так", "так")]
    [InlineData("так-", "так")]
    [InlineData("'привет'", "привет")]
    [InlineData("--'ok'--", "ok")]
    [InlineData("\u2019привет\u2019", "привет")]
    [InlineData("\u02BCok\u02BC", "ok")]
    public void GetWords_HyphensAndApostrophesAtTheEdges_AreTrimmed(string text, string expected)
    {
        // Act & Assert
        text.GetWords().Should().ContainSingle().Which.Should().Be(expected);
    }

    [Theory]
    [InlineData("кто-то")]
    [InlineData("don't")]
    [InlineData("п'ять")]
    public void GetWords_HyphenOrApostropheInsideAWord_KeepsTheWordWhole(string word)
    {
        // Act & Assert
        $"сказал {word}.".GetWords().Should().Equal("сказал", word);
    }

    [Theory]
    [InlineData("п\u2019ять")]
    [InlineData("п\u02BCять")]
    public void GetWords_TypographicOrModifierLetterApostrophe_JoinsTheWordAsAsciiApostrophe(string word)
    {
        // Act & Assert
        $"сказал {word} и п'ять".GetWords().Should().Equal("сказал", "п'ять", "и", "п'ять");
    }

    [Fact]
    public void GetWords_YoAndYe_StayDistinct()
    {
        // Act & Assert
        "еще ещё".GetWords().Should().Equal("еще", "ещё");
    }

    [Fact]
    public void GetWords_Numbers_AreWords()
    {
        // Act & Assert
        "в 2024 году 100% и ½".GetWords().Should().Equal("в", "2024", "году", "100", "и", "½");
    }

    [Fact]
    public void GetWords_Emojis_AreNotWordsButStillCountAsEmojis()
    {
        // Arrange
        const string text = "Ура 😀 ❤️";

        // Act & Assert
        text.GetWords().Should().Equal("ура");
        text.GetEmojis().Should().Equal("😀", "❤️");
    }

    [Theory]
    [InlineData("🥹")]
    [InlineData("🫠")]
    [InlineData("🫶🏻")]
    [InlineData("🩷")]
    [InlineData("🫨")]
    [InlineData("🫩")]
    [InlineData("🫱🏻‍🫲🏼")]
    [InlineData("🙂‍↔️")]
    [InlineData("🐦‍🔥")]
    [InlineData("🇺🇦")]
    [InlineData("👨‍👩‍👧‍👦")]
    [InlineData("1️⃣")]
    public void GetEmojis_AWholeEmojiSequence_IsOneEmoji(string emoji)
    {
        // Act & Assert
        emoji.GetEmojis().Should().Equal(emoji);
    }

    [Fact]
    public void GetEmojis_ATextStyleSymbol_Counts_ButBareDigitsDoNot()
    {
        // Act & Assert
        "ok 123 ♥".GetEmojis().Should().Equal("♥");
    }

    [Fact]
    public void GetWords_ImplausiblyLongToken_IsDropped()
    {
        // Act & Assert
        $"ok {new string('a', 30)}".GetWords().Should().Equal("ok");
    }
}
