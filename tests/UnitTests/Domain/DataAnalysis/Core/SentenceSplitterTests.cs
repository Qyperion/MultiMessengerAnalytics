using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class SentenceSplitterTests
{
    [Fact]
    public void Split_NullText_ThrowsBecauseInputIsNotGuarded()
    {
        // Arrange & Act
        var act = () => SentenceSplitter.Split(null!);

        // Assert
        act.Should().Throw<NullReferenceException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t \n \r ")]
    public void Split_EmptyOrWhitespace_ReturnsNoSentences(string text)
    {
        // Act & Assert
        SentenceSplitter.Split(text).Should().BeEmpty();
    }

    [Fact]
    public void Split_SingleSentenceWithoutTerminator_ReturnsThatSentence()
    {
        // Act & Assert
        SentenceSplitter.Split("Hello there").Should().ContainSingle().Which.Should().Be("Hello there");
    }

    [Theory]
    [InlineData('.')]
    [InlineData('!')]
    [InlineData('?')]
    [InlineData('\n')]
    [InlineData('\r')]
    public void Split_OnEachSeparator_SplitsIntoTwoSentences(char separator)
    {
        // Arrange & Act
        var text = $"first{separator}second";

        // Assert
        SentenceSplitter.Split(text).Should().Equal("first", "second");
    }

    [Fact]
    public void Split_ConsecutiveSeparators_DropTheEmptyFragments()
    {
        // Act & Assert
        SentenceSplitter.Split("first...second").Should().Equal("first", "second");
    }

    [Fact]
    public void Split_CarriageReturnLineFeedPair_ProducesNoEmptyFragment()
    {
        // Act & Assert
        SentenceSplitter.Split("first\r\nsecond").Should().Equal("first", "second");
    }

    [Fact]
    public void Split_SeparatorOnlyInput_ReturnsNoSentences()
    {
        // Act & Assert
        SentenceSplitter.Split(".!?\r\n").Should().BeEmpty();
    }

    [Fact]
    public void Split_TrimsWhitespaceSurroundingEachSentence()
    {
        // Act & Assert
        SentenceSplitter.Split("   first   .   second   ").Should().Equal("first", "second");
    }

    [Fact]
    public void Split_FragmentShorterThanMinimumLength_IsDropped()
    {
        // MinSentenceLength is 4: a three-character fragment falls below the sentence floor.

        // Act & Assert
        SentenceSplitter.Split("abc").Should().BeEmpty();
    }

    [Fact]
    public void Split_FragmentAtExactlyMinimumLength_IsKept()
    {
        // Act & Assert
        SentenceSplitter.Split("abcd").Should().ContainSingle().Which.Should().Be("abcd");
    }

    [Fact]
    public void Split_MixedMultiLineSample_KeepsOnlySentencesAtOrAboveMinimumLength()
    {
        // Arrange & Act
        var text = "Hey there! How are you?\nI am fine. ok";

        // Assert
        SentenceSplitter.Split(text).Should().Equal("Hey there", "How are you", "I am fine");
    }
}
