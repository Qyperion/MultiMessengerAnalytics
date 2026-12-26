using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Styling;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class ProportionBarTests
{
    [Fact]
    public void Label_TakesTheFillsLabelColorUpToTheFillsEnd_AndTheDarkOnePastIt()
    {
        // Arrange
        var bar = new BarProbe(value: 1, max: 8, UserColorsPalette.Primary, "Mara Member");

        // Act
        var style = bar.ShownLabelStyle;

        // Assert
        style.Should().Be($"background-image:linear-gradient(to right,{BarLabel.Light} 12.5%,{BarLabel.Dark} 12.5%);");
    }

    [Fact]
    public void Label_TooLongForAShortFill_IsWrittenPastTheFillsEnd_Dark()
    {
        // Arrange
        var bar = new BarProbe(value: 1, max: 20, UserColorsPalette.Primary, "Volodymyr", narrowestWidthPx: 480);

        // Act
        var style = bar.ShownLabelStyle;

        // Assert
        style.Should().Be($"left:5%;color:{BarLabel.Dark};");
    }

    [Theory]
    [InlineData(12, "Volodymyr")]
    [InlineData(10, "A name too long for either side")]
    public void Label_StaysInsideTheFill_WhenTheFillHoldsIt_OrNeitherSideDoes(double value, string label)
    {
        // Arrange
        var bar = new BarProbe(value, max: 20, UserColorsPalette.Primary, label, narrowestWidthPx: 300);

        // Act
        var style = bar.ShownLabelStyle;

        // Assert
        style.Should().StartWith("background-image:linear-gradient(");
    }

    private sealed class BarProbe : ProportionBarComponent
    {
        public BarProbe(double value, double max, string fillColor, string label, double? narrowestWidthPx = null)
        {
            Value = value;
            Max = max;
            FillColor = fillColor;
            Label = label;
            NarrowestWidthPx = narrowestWidthPx;
        }

        public string ShownLabelStyle => LabelStyle;
    }
}
