using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Styling;

public class HexColorTests
{
    [Theory]
    [InlineData("#1890ff", 24, 144, 255)]
    [InlineData("#1890FF", 24, 144, 255)]
    [InlineData("#000000", 0, 0, 0)]
    public void TryParse_ReadsTheThreeChannels(string text, byte red, byte green, byte blue)
    {
        // Act
        var parsed = HexColor.TryParse(text, out var color);

        // Assert
        parsed.Should().BeTrue();
        color.Should().Be(new HexColor(red, green, blue));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("var(--wr-me)")]
    [InlineData("#fff")]
    [InlineData("1890ff")]
    [InlineData("#1890fg")]
    [InlineData(" #1890f")]
    public void TryParse_RefusesAnythingButRrggbb(string? text)
    {
        // Act & Assert
        HexColor.TryParse(text, out _).Should().BeFalse();
    }

    [Fact]
    public void Parse_OfAnotherNotation_Throws()
    {
        // Act
        var parse = () => HexColor.Parse("#fff");

        // Assert
        parse.Should().Throw<FormatException>();
    }

    [Fact]
    public void ToString_WritesLowerCaseRrggbb()
    {
        // Act & Assert
        HexColor.Parse("#1890FF").ToString().Should().Be("#1890ff");
    }

    [Theory]
    [InlineData(0.45, MidpointRounding.ToZero, "#7fc1ff")]
    [InlineData(0.45, MidpointRounding.AwayFromZero, "#80c2ff")]
    [InlineData(0.85, MidpointRounding.ToZero, "#dceeff")]
    [InlineData(0.5, MidpointRounding.AwayFromZero, "#8cc8ff")]
    [InlineData(0, MidpointRounding.ToZero, "#1890ff")]
    [InlineData(1, MidpointRounding.ToZero, "#ffffff")]
    public void TowardWhite_MovesEachChannelTheRatioOfTheWay_RoundedAsAsked(double ratio, MidpointRounding rounding, string expected)
    {
        // Act & Assert
        HexColor.Parse("#1890ff").TowardWhite(ratio, rounding).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("#000000", 0)]
    [InlineData("#ffffff", 1)]
    [InlineData("#1890ff", 0.2736)]
    public void RelativeLuminance_FollowsWcag(string color, double expected)
    {
        // Act & Assert
        HexColor.Parse(color).RelativeLuminance.Should().BeApproximately(expected, 0.0001);
    }

    [Theory]
    [InlineData("#ff0000", 0d)]
    [InlineData("#00ff00", 120d)]
    [InlineData("#0000ff", 240d)]
    [InlineData("#722ed1", 265.03d)]
    [InlineData("#bfbfbf", null)]
    public void Hue_IsInDegrees_AndNoneForAGrey(string color, double? expected)
    {
        // Act
        var hue = HexColor.Parse(color).Hue;

        // Assert
        if (expected is { } degrees)
            hue.Should().BeApproximately(degrees, 0.01);
        else
            hue.Should().BeNull();
    }

    [Fact]
    public void ToRgba_WritesTheAlphaWithADot_WhateverTheCulture()
    {
        // Arrange
        using var _ = CultureScope.Use("uk-UA");

        // Act
        var rgba = HexColor.Parse("#1890ff").ToRgba(0.5833333);

        // Assert
        rgba.Should().Be("rgba(24, 144, 255, 0.583)");
    }
}
