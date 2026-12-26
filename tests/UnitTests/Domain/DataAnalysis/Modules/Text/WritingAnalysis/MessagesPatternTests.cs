using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text.WritingAnalysis;

public class MessagesPatternTests
{
    [Fact]
    public void EmptyMessages_LeaveCountsAtZero_AndSharesUnmeasured()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.SentencesCount.Should().Be(0);
        pattern.CommasFraction.Should().BeNull();
        pattern.MeanSentenceLength.Should().BeNull();
        pattern.ShoutingMessagesCount.Should().Be(0);
        pattern.ShoutingMessagesPercentage.Should().BeNull();
        pattern.StretchingMessagesCount.Should().Be(0);
        pattern.StretchingMessagesPercentage.Should().BeNull();
        pattern.Fingerprint.TotalPunctuationCount.Should().Be(0);
        pattern.TotalCharsCaseInfo.UppercaseCharsCount.Should().Be(0);
    }

    [Fact]
    public void MessagesWithoutTextOrOnlyOneCharacterAfterTrim_AreIgnored()
    {
        // Arrange
        IReadOnlyCollection<Message> messages =
        [
            TestMessages.Unattributed(""),
            TestMessages.Unattributed(" "),
            TestMessages.Unattributed(" A "),
            TestMessages.Unattributed("b"),
            TestMessages.Unattributed("Forwarded text", isForwarded: true),
        ];

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.SentencesCount.Should().Be(0);
        pattern.MeanSentenceLength.Should().BeNull();
        pattern.ShoutingMessagesCount.Should().Be(0);
        pattern.StretchingMessagesCount.Should().Be(0);
        pattern.Fingerprint.TotalPunctuationCount.Should().Be(0);
    }

    [Fact]
    public void Links_AreRemovedBeforeCalculatingTextMetrics()
    {
        // Arrange
        var messages = TestMessages.Texts("A https://example.com B");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.TotalCharsCaseInfo.UppercaseCharsCount.Should().Be(2);
        pattern.TotalCharsCaseInfo.LowercaseCharsCount.Should().Be(0);
        pattern.FirstMessagesCharsCaseInfo.UppercaseCharsCount.Should().Be(1);
        pattern.PunctuationMarksList.Should().BeEmpty();
    }

    [Fact]
    public void CaseInfo_CountsLatinAndCyrillicUppercaseAndLowercaseCharacters()
    {
        // Arrange
        var messages = TestMessages.Texts("Hello", "Привіт", "друг");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.TotalCharsCaseInfo.UppercaseCharsCount.Should().Be(2);
        pattern.TotalCharsCaseInfo.LowercaseCharsCount.Should().Be(13);
        pattern.FirstMessagesCharsCaseInfo.UppercaseCharsCount.Should().Be(2);
        pattern.FirstMessagesCharsCaseInfo.LowercaseCharsCount.Should().Be(1);
        pattern.FirstSentencesCharsCaseInfo.UppercaseCharsCount.Should().Be(2);
        pattern.FirstSentencesCharsCaseInfo.LowercaseCharsCount.Should().Be(1);
    }

    [Fact]
    public void SentenceSplit_TreatsEachLineAsItsOwnSentence()
    {
        // Arrange — three lines, none ending with terminating punctuation.
        var messages = TestMessages.Texts("Привіт\nЯ зараз йду додому\nБуде через 5 хвилин");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert — without line splitting this would be one sentence.
        pattern.SentencesCount.Should().Be(3);
        pattern.FirstSentencesCharsCaseInfo.UppercaseCharsCount.Should().Be(3);
        pattern.FirstSentencesCharsCaseInfo.LowercaseCharsCount.Should().Be(0);
    }

    [Fact]
    public void SentenceSplit_HandlesWindowsLineEndingsWithoutEmptyFragments()
    {
        // Arrange — CRLF would otherwise leave a stray fragment between \r and \n.
        var messages = TestMessages.Texts("First line here\r\nSecond line here");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.SentencesCount.Should().Be(2);
    }

    [Fact]
    public void FirstSentenceCase_IgnoresWhitespaceAfterTerminatorWithinAMessage()
    {
        // Arrange — three sentences in one message, each genuinely starting with an uppercase letter.
        // Without trimming, the two sentences after a terminator would start with the trailing space
        // and be miscounted as lowercase.
        var messages = TestMessages.Texts("Добрий день. Що нового? Добре пишу.");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.FirstSentencesCharsCaseInfo.UppercaseCharsCount.Should().Be(3);
        pattern.FirstSentencesCharsCaseInfo.LowercaseCharsCount.Should().Be(0);
        pattern.FirstSentencesCharsCaseInfo.UppercaseCharsRatio.Should().Be(1);
    }

    [Fact]
    public void FirstCharCase_ExcludesNonLettersFromBothCountsAndRatio()
    {
        // Arrange — first chars are a digit and a letter. Case is meaningless for the digit, so it must
        // fall out of the ratio denominator rather than counting as lowercase.
        var messages = TestMessages.Texts("2024 was a good year.", "Hello there friend.");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert — only the letter-initial message participates; ratio is 1/1, not 1/2.
        pattern.FirstMessagesCharsCaseInfo.UppercaseCharsCount.Should().Be(1);
        pattern.FirstMessagesCharsCaseInfo.LowercaseCharsCount.Should().Be(0);
        pattern.FirstMessagesCharsCaseInfo.UppercaseCharsRatio.Should().Be(1);

        pattern.FirstSentencesCharsCaseInfo.UppercaseCharsCount.Should().Be(1);
        pattern.FirstSentencesCharsCaseInfo.LowercaseCharsCount.Should().Be(0);
        pattern.FirstSentencesCharsCaseInfo.UppercaseCharsRatio.Should().Be(1);
    }

    [Fact]
    public void SentenceSplitByDot_IgnoresSegmentsShorterThanMinimumLength()
    {
        // Arrange
        var messages = TestMessages.Texts("Hi. Long sentence. ok. Next");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.SentencesCount.Should().Be(2);
        pattern.MeanSentenceLength.Should().Be(8.5);
    }

    [Fact]
    public void CommasLastCharactersAndPunctuationLists_AreCalculatedFromProcessedText()
    {
        // Arrange
        var messages = TestMessages.Texts("Hi, Bob!", "Fine.");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.CommasFraction.Should().BeApproximately(1.0 / 15, 0.0001);
        pattern.MessageEndings.Should().BeEquivalentTo(new[] { ("!", 1), (".", 1) });
        pattern.PunctuationMarksList.Should().ContainEquivalentOf((',', 1));
        pattern.PunctuationMarksList.Should().ContainEquivalentOf(('!', 1));
        pattern.PunctuationMarksList.Should().ContainEquivalentOf(('.', 1));
    }

    [Fact]
    public void LastCharacters_SkipMarksNobodySees()
    {
        // Arrange
        var messages = TestMessages.Texts("Wow!\u200E", "Love it \u2764\uFE0F", "ok \u200D\u200B");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.MessageEndings.Should().BeEquivalentTo(new[] { ("!", 1), ("k", 1) });
        pattern.EmojiEndingsCount.Should().Be(1);
    }

    [Fact]
    public void AnyEmojiEnding_IsCountedAsOneKind()
    {
        // Arrange — a keycap, an emoji from the basic plane, one from beyond it and one with a skin tone.
        var messages = TestMessages.Texts("ok 1\uFE0F\u20E3", "ok \u2764\uFE0F", "ok \uD83D\uDE00", "ok \uD83D\uDC4D\uD83C\uDFFD");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.EmojiEndingsCount.Should().Be(4);
        pattern.MessageEndings.Should().BeEmpty();
    }

    [Fact]
    public void LastCharacters_KeepACombiningMarkWithItsLetter()
    {
        // Arrange
        var messages = TestMessages.Texts("cafe\u0301");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.MessageEndings.Should().BeEquivalentTo(new[] { ("e\u0301", 1) });
    }

    [Fact]
    public void FromMessages_NonEmptyText_RunsFullPipeline()
    {
        // Arrange
        var messages = TestMessages.Texts("Hello, world!");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.TotalCharsCaseInfo.Should().NotBeNull();
        pattern.TotalCharsCaseInfo.UppercaseCharsCount.Should().Be(1);
        pattern.PunctuationMarksList.Should().NotBeEmpty();
    }

    [Fact]
    public void FromMessages_AllMessagesFilteredByWithText_ShortCircuits()
    {
        // Arrange — non-empty input but every message is forwarded or whitespace; WithText() yields zero.
        IReadOnlyCollection<Message> messages =
        [
            TestMessages.Unattributed(string.Empty),
            TestMessages.Unattributed("   "),
            TestMessages.Unattributed("forwarded only", isForwarded: true),
        ];

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.SentencesCount.Should().Be(0);
        pattern.MeanSentenceLength.Should().BeNull();
        pattern.CommasFraction.Should().BeNull();
        pattern.Fingerprint.TotalPunctuationCount.Should().Be(0);
        pattern.TotalCharsCaseInfo.UppercaseCharsCount.Should().Be(0);
    }

    [Fact]
    public void GetSentences_SplitsOnBangAndQuestion()
    {
        // Arrange — three sentences delimited by `!`, `?`, `.`.
        var messages = TestMessages.Texts("Hi there! How are you doing? Doing great today.");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert — each fragment passes the >=4 length filter, so all three count.
        pattern.SentencesCount.Should().Be(3);
    }

    [Fact]
    public void MeanSentenceLength_NotInflatedByMissingDots()
    {
        // Arrange — sentences that end in "?!" and none in a dot: each is a sentence of its own.
        var messages = TestMessages.Texts("Why?! What now?! Where are we going?!");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.SentencesCount.Should().BeGreaterThan(1);
        pattern.MeanSentenceLength.Should().BeLessThan("Why?! What now?! Where are we going?!".Length);
    }

    [Fact]
    public void Empty_ExposesNonNullEmptyCollectionsAndZeroMetrics()
    {
        // Arrange & Act
        var empty = MessagesPattern.Empty;

        // Assert
        empty.TotalCharsCaseInfo.Should().NotBeNull();
        empty.FirstMessagesCharsCaseInfo.Should().NotBeNull();
        empty.FirstSentencesCharsCaseInfo.Should().NotBeNull();
        empty.MessageEndings.Should().NotBeNull().And.BeEmpty();
        empty.EmojiEndingsCount.Should().Be(0);
        empty.PunctuationMarksList.Should().NotBeNull().And.BeEmpty();
        empty.Fingerprint.Should().NotBeNull();
        empty.SentencesCount.Should().Be(0);
    }

    [Fact]
    public void CharCaseInfo_WithoutALetter_HasNoRatio()
    {
        // Arrange

        // Act
        var info = new CharCaseInfo(0, 0);

        // Assert
        info.UppercaseCharsRatio.Should().BeNull();
    }

    [Fact]
    public void NoText_LeavesEveryShareAndMeanUnmeasured_AndEveryCountAtZero()
    {
        // Arrange — media and a link: messages, but no text to measure.
        IReadOnlyCollection<Message> messages =
        [
            TestMessages.Unattributed(string.Empty),
            TestMessages.Unattributed("https://example.com/page"),
        ];

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.MeanSentenceLength.Should().BeNull();
        pattern.CommasFraction.Should().BeNull();
        pattern.TotalCharsCaseInfo.UppercaseCharsRatio.Should().BeNull();
        pattern.FirstSentencesCharsCaseInfo.UppercaseCharsRatio.Should().BeNull();
        pattern.FirstMessagesCharsCaseInfo.UppercaseCharsRatio.Should().BeNull();
        pattern.Fingerprint.MultiPunctuationMessagesPercentage.Should().BeNull();
        pattern.ShoutingMessagesPercentage.Should().BeNull();
        pattern.StretchingMessagesPercentage.Should().BeNull();
        pattern.SentencesCount.Should().Be(0);
        pattern.ShoutingMessagesCount.Should().Be(0);
        pattern.StretchingMessagesCount.Should().Be(0);
        pattern.Fingerprint.MultiDotsCount.Should().Be(0);
    }

    [Fact]
    public void OneText_MeasuresEveryShareAndMean()
    {
        // Arrange
        var messages = TestMessages.Texts("Hello there, my friend.");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.MeanSentenceLength.Should().Be("Hello there, my friend".Length);
        pattern.CommasFraction.Should().BeApproximately(1.0 / ("Hello there, my friend.".Length + 1), 1e-9);
        pattern.TotalCharsCaseInfo.UppercaseCharsRatio.Should().BeApproximately(1.0 / 18, 1e-9);
        pattern.FirstSentencesCharsCaseInfo.UppercaseCharsRatio.Should().Be(1);
        pattern.FirstMessagesCharsCaseInfo.UppercaseCharsRatio.Should().Be(1);
        pattern.Fingerprint.MultiPunctuationMessagesPercentage.Should().Be(0);
        pattern.ShoutingMessagesPercentage.Should().Be(0);
        pattern.StretchingMessagesPercentage.Should().Be(0);
    }

    [Fact]
    public void TextWithoutALetterOrASentence_LeavesTheCaseSharesAndTheSentenceLengthUnmeasured()
    {
        // Arrange
        var messages = TestMessages.Texts("👍", "+1");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.TotalCharsCaseInfo.UppercaseCharsRatio.Should().BeNull();
        pattern.FirstMessagesCharsCaseInfo.UppercaseCharsRatio.Should().BeNull();
        pattern.MeanSentenceLength.Should().BeNull();
        pattern.CommasFraction.Should().Be(0);
        pattern.ShoutingMessagesPercentage.Should().Be(0);
    }
}
