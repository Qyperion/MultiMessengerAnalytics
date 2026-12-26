using AwesomeAssertions;

using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class PunctuationFingerprintTests
{
    [Fact]
    public void Fingerprint_EmptyMessages_ProducesDefaultEmptyFingerprint()
    {
        // Arrange
        var messages = TestMessages.Texts();

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        var fp = pattern.Fingerprint;
        fp.Should().NotBeNull();
        fp.TotalPunctuationCount.Should().Be(0);
        fp.PunctuationDistribution.Should().BeEmpty();
        fp.MultiDotsCount.Should().Be(0);
        fp.MultiExclamationCount.Should().Be(0);
        fp.MultiQuestionCount.Should().Be(0);
        fp.InterrobangCount.Should().Be(0);
        fp.MultiPunctuationMessagesPercentage.Should().BeNull();
    }

    [Fact]
    public void Fingerprint_OnlyDots_DistributionIsAllDots()
    {
        // Arrange — ".." passes the trim-length filter and is pure punctuation.
        var messages = Enumerable.Range(0, 5).Select(_ => "..").ToArray();

        // Act
        var pattern = AnalysisModules.WritingPattern(TestMessages.Texts(messages));

        // Assert
        var fp = pattern.Fingerprint;
        fp.PunctuationDistribution.Should().ContainKey('.');
        fp.PunctuationDistribution['.'].Should().BeApproximately(1.0, 0.0001);
        fp.PunctuationDistribution.Should().NotContainKey(',');
        fp.MultiDotsCount.Should().Be(5);
        fp.MultiPunctuationMessagesPercentage.Should().Be(100.0);
    }

    [Fact]
    public void Fingerprint_RepeatedDots_AreCountedAsMultiDots()
    {
        // Arrange
        var messages = TestMessages.Texts("hello...");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        var fp = pattern.Fingerprint;
        fp.MultiDotsCount.Should().Be(1);
        fp.MultiExclamationCount.Should().Be(0);
        fp.MultiQuestionCount.Should().Be(0);
        fp.InterrobangCount.Should().Be(0);
        fp.MultiPunctuationMessagesPercentage.Should().Be(100.0);
    }

    [Fact]
    public void Fingerprint_MixedExclamationAndQuestion_AreCountedAsInterrobang()
    {
        // Arrange
        var messages = TestMessages.Texts("wow!?!?");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        var fp = pattern.Fingerprint;
        fp.InterrobangCount.Should().Be(1);
        fp.MultiExclamationCount.Should().Be(0);
        fp.MultiQuestionCount.Should().Be(0);
        fp.MultiPunctuationMessagesPercentage.Should().Be(100.0);
    }

    [Fact]
    public void Fingerprint_RepeatedExclamation_IsCountedSeparately()
    {
        // Arrange
        var messages = TestMessages.Texts("Wow!!! That!");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        var fp = pattern.Fingerprint;
        fp.MultiExclamationCount.Should().Be(1);
        fp.MultiQuestionCount.Should().Be(0);
        fp.InterrobangCount.Should().Be(0);
    }

    [Fact]
    public void Fingerprint_RepeatedQuestion_IsCountedSeparately()
    {
        // Arrange
        var messages = TestMessages.Texts("really??? maybe?");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        var fp = pattern.Fingerprint;
        fp.MultiQuestionCount.Should().Be(1);
        fp.MultiExclamationCount.Should().Be(0);
        fp.InterrobangCount.Should().Be(0);
    }

    [Fact]
    public void Fingerprint_NoMultiPunctuation_HasZeroCounts()
    {
        // Arrange
        var messages = TestMessages.Texts("Plain text. No drama!");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        var fp = pattern.Fingerprint;
        fp.MultiDotsCount.Should().Be(0);
        fp.MultiExclamationCount.Should().Be(0);
        fp.MultiQuestionCount.Should().Be(0);
        fp.InterrobangCount.Should().Be(0);
        fp.MultiPunctuationMessagesPercentage.Should().Be(0);
    }

    [Fact]
    public void Fingerprint_MultiPunctuationPercentage_CountsMessagesNotMatches()
    {
        // Arrange — 4 messages, 2 contain multi-punctuation patterns.
        var messages = TestMessages.Texts("ok...", "really?!", "fine.", "bye!");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        var fp = pattern.Fingerprint;
        fp.MultiDotsCount.Should().Be(1);
        fp.InterrobangCount.Should().Be(1);
        fp.MultiPunctuationMessagesPercentage.Should().BeApproximately(50.0, 0.0001);
    }

    [Fact]
    public void Fingerprint_DistributionSumsToOne_AcrossAllMarks()
    {
        // Arrange
        var messages = TestMessages.Texts("Hi, world! How are you? Fine.");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        var fp = pattern.Fingerprint;
        fp.TotalPunctuationCount.Should().Be(4);
        fp.PunctuationDistribution.Values.Sum().Should().BeApproximately(1.0, 0.0001);
    }
}
