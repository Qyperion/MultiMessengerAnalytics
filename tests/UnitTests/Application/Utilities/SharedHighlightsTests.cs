using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class SharedHighlightsTests
{
    [Fact]
    public void DaysOf_CountsThePeriodsDays_AndNamesItsRange()
    {
        // Arrange
        var period = new TimePeriod(new DateTime(2024, 3, 1), new DateTime(2024, 3, 3));

        // Act
        var card = SharedHighlights.DaysOf(period);

        // Assert
        card.Value.Should().Be(NumberFormat.Quantity(3, "day"));
        card.Caption.Should().Be(PeriodLabel.DayRange(period));
    }

    [Fact]
    public void ACardWithNothingToShow_ReadsAsADash_WithoutACaption()
    {
        // Act
        var card = SharedHighlights.DaysOf(null);

        // Assert
        card.Should().Be(new KpiText(Placeholder.Missing, string.Empty));
        SharedHighlights.BusiestHour(null).Should().Be(Placeholder.Missing);
        SharedHighlights.TopWord([]).Should().BeNull();
    }

    [Fact]
    public void TopWord_IsTheFirstShownWord()
    {
        // Act
        var card = SharedHighlights.TopWord([new WordElement("release", 12), new WordElement("build", 7)]);

        // Assert
        card.Should().Be(new KpiText("release", TopWordLabel.Caption(12)));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void TopWord_IsLeftOut_BelowThreeUses(int uses, bool shown)
    {
        // Act
        var card = SharedHighlights.TopWord([new WordElement("aptek", uses), new WordElement("cash", uses)]);

        // Assert
        if (shown)
            card.Should().Be(new KpiText("aptek", TopWordLabel.Caption(uses)));
        else
            card.Should().BeNull();
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void TopEmoji_IsLeftOut_BelowThreeUses(int uses, bool shown)
    {
        // Act
        var card = SharedHighlights.TopEmoji(new EmojiHighlight { Emoji = "⚡", Count = uses });

        // Assert
        if (shown)
            card.Should().Be(new KpiText("⚡", TopEmojiLabel.Caption(uses)));
        else
            card.Should().BeNull();
    }

    [Fact]
    public void BusiestHour_IsItsHourRange()
    {
        // Act
        var value = SharedHighlights.BusiestHour(new HourHighlight { Hour = 9, MessagesCount = 40 });

        // Assert
        value.Should().Be(HourRange.Of(9));
    }
}
