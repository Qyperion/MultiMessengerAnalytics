using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Styling;

public class CssPxTests
{
    [Fact]
    public void Of_WritesTheLengthAsCssReadsIt_WhateverTheCulture()
    {
        // Arrange
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("uk-UA").Clone();
        culture.NumberFormat.NegativeSign = "−";
        using var _ = CultureScope.Use(culture);

        // Act
        var lengths = new[] { CssPx.Of(300), CssPx.Of(-4) };

        // Assert
        lengths.Should().Equal("300px", "-4px");
    }
}
