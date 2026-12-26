using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class StylometricFingerprintTests
{
    private static StylometricFingerprint BuildFingerprint(IReadOnlyCollection<Message> messages)
    {
        var cache = new MessagesCache(messages);
        var count = new CountStatistics(cache, new StatisticsConfiguration());
        var pattern = MessagesPattern.FromTextFacts(cache.TextFacts);
        var words = new WordsStatistics(cache);
        return new StylometricFingerprint(count, pattern, words);
    }

    [Fact]
    public void Dimensions_ShouldHaveExpectedCount()
    {
        // Arrange
        var messages = TestMessages.Texts("Hello world!", "Another message here.");

        // Act
        var fp = BuildFingerprint(messages);

        // Assert
        fp.Dimensions.Should().HaveCount(8);
    }

    [Fact]
    public void Dimensions_ShouldHaveStableNames()
    {
        // Arrange
        var messages = TestMessages.Texts("Hello world!", "Another message here.");

        // Act
        var fp = BuildFingerprint(messages);

        // Assert
        fp.Dimensions.Select(d => d.Dimension).Should().Equal(Enum.GetValues<StyleDimension>());
    }

    [Fact]
    public void Dimensions_EachCarryAPositiveComparisonScale()
    {
        // Arrange
        var messages = TestMessages.Texts("Hello world!", "Another message here.");

        // Act
        var fp = BuildFingerprint(messages);

        // Assert
        fp.Dimensions.Should().OnlyContain(d => d.LogOffset > 0 && d.TypicalLogSpread > 0);
    }

    [Fact]
    public void Dimensions_RawValue_PercentDimensionsUseHundredScale()
    {
        // Arrange
        var messages = TestMessages.Texts("Hello, World!", "ANOTHER short message.");
        var cache = new MessagesCache(messages);
        var count = new CountStatistics(cache, new StatisticsConfiguration());
        var pattern = MessagesPattern.FromTextFacts(cache.TextFacts);

        // Act
        var fingerprint = BuildFingerprint(messages);

        // Assert — non-percent dimensions keep their natural unit...
        var meanLen = fingerprint.Dimensions.Single(d => d.Dimension == StyleDimension.MeanMessageLength);
        meanLen.RawValue.Should().Be(count.MeanMessageLength);

        var commas = fingerprint.Dimensions.Single(d => d.Dimension == StyleDimension.Commas);
        commas.RawValue.Should().Be(pattern.CommasFraction * 100.0);

        var uppercase = fingerprint.Dimensions.Single(d => d.Dimension == StyleDimension.Uppercase);
        uppercase.RawValue.Should().Be(pattern.TotalCharsCaseInfo.UppercaseCharsRatio * 100.0);
    }

    [Fact]
    public void VocabularyRichness_HasNoValue_BelowOneWindowOfWords_WhileTheOtherDimensionsDo()
    {
        // Arrange
        int window = StatisticsConstants.Vocabulary.RichnessWindowWords;
        var fewWords = TestMessages.Texts("Hello, world!", "Another short message.");
        var oneWindow = TestMessages.Texts(string.Join(' ', Enumerable.Range(0, window).Select(index => $"w{index:D4}")));

        // Act
        var shortFingerprint = BuildFingerprint(fewWords);
        var windowFingerprint = BuildFingerprint(oneWindow);

        // Assert
        shortFingerprint.Dimensions.Single(d => d.Dimension == StyleDimension.VocabularyRichness).RawValue.Should().BeNull();
        shortFingerprint.Dimensions.Where(d => d.Dimension != StyleDimension.VocabularyRichness)
            .Should().OnlyContain(d => d.RawValue.HasValue);
        windowFingerprint.Dimensions.Single(d => d.Dimension == StyleDimension.VocabularyRichness).RawValue.Should().Be(1);
    }

    [Fact]
    public void ASideWithoutText_HasNoValueOnAnyDimension()
    {
        // Arrange
        IReadOnlyCollection<Message> textless = [TestMessages.Unattributed(null), TestMessages.Unattributed(string.Empty)];

        // Act
        var fingerprint = BuildFingerprint(textless);

        // Assert
        fingerprint.Dimensions.Should().HaveCount(8).And.OnlyContain(d => d.RawValue == null);
    }
}
