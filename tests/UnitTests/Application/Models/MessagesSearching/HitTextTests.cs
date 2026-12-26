using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.MessagesSearching;

public class HitTextTests
{
    private const int CollapsedMatchReach = StatisticsDisplayConstants.Messages.CollapsedMatchReach;

    [Theory]
    [InlineData(StatisticsDisplayConstants.Messages.CollapsedTextLength, false)]
    [InlineData(StatisticsDisplayConstants.Messages.CollapsedTextLength + 1, true)]
    public void Of_CutsOnlyATextLongerThanThreeLines(int length, bool collapsible)
    {
        // Arrange
        TextSegment[] segments = [Plain(Filler(length))];

        // Act
        var text = HitText.Of(segments);

        // Assert
        text.IsCollapsible.Should().Be(collapsible);
        text.Collapsed.Should().BeSameAs(segments);
    }

    [Fact]
    public void Of_LongTextWithAnEarlyMatch_IsCutFromItsStart()
    {
        // Arrange
        TextSegment[] segments = [Plain(Filler(CollapsedMatchReach)), Match("Claude"), Plain(Filler(400))];

        // Act
        var text = HitText.Of(segments);

        // Assert
        text.IsCollapsible.Should().BeTrue();
        text.Full.Should().BeSameAs(segments);
        text.Collapsed.Should().BeSameAs(segments);
    }

    [Fact]
    public void Of_LongTextWithALateMatch_OpensAtTheWordsBeforeTheMatch()
    {
        // Arrange
        string before = Filler(CollapsedMatchReach) + "Yesterday the new model from Anthropic, released today, is called ";
        TextSegment[] segments = [Plain(before), Match("Claude"), Plain(" and it writes code."), Match("Claude")];

        // Act
        var text = HitText.Of(segments);

        // Assert
        text.IsCollapsible.Should().BeTrue();
        text.Full.Should().BeSameAs(segments);
        text.Collapsed.Select(segment => (segment.Text, segment.IsHighlighted)).Should().Equal(
            ("… the new model from Anthropic, released today, is called ", false),
            ("Claude", true),
            (" and it writes code.", false),
            ("Claude", true));
    }

    [Fact]
    public void Of_LateMatchAfterAWordLongerThanTheLead_CutsInsideTheWord()
    {
        // Arrange
        string url = "https://example.com/" + new string('a', 80);
        TextSegment[] segments = [Plain(Filler(CollapsedMatchReach) + url), Match("Claude"), Plain(Filler(100))];

        // Act
        var text = HitText.Of(segments);

        // Assert
        text.Collapsed[0].Text.Should().Be("…" + url[^StatisticsDisplayConstants.Messages.FragmentLeadLength..]);
        text.Collapsed[1].Should().BeSameAs(segments[1]);
    }

    private static TextSegment Plain(string text) => new() { Text = text };

    private static TextSegment Match(string text) => new() { Text = text, IsHighlighted = true };

    // A length divisible by five ends with a space, so the text after it starts a new word.
    private static string Filler(int length) =>
        string.Concat(Enumerable.Repeat("word ", length / 5 + 1))[..length];
}
