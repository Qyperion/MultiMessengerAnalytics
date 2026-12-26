using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class DatePickerFormatTests
{
    [Theory]
    [InlineData("uk-UA", "25.05.2017")]
    [InlineData("en-US", "5/25/2017")]
    public void ShortDate_FormattedByInterfaceCulture_MatchesRegionalShortDate(string regionalCulture, string expected)
    {
        // Arrange
        using var _ = CultureScope.Use(regionalCulture);

        // Act
        var pattern = DatePickerFormat.ShortDate;

        // Assert
        new DateTime(2017, 5, 25).ToString(pattern, CultureInfo.GetCultureInfo("en-US")).Should().Be(expected);
    }

    [Fact]
    public void ShortDate_SlashPlaceholder_IsReplacedWithRegionalSeparator()
    {
        // Arrange
        var regional = (CultureInfo)CultureInfo.GetCultureInfo("en-US").Clone();
        regional.DateTimeFormat.DateSeparator = ".";
        using var _ = CultureScope.Use(regional);

        // Act
        var pattern = DatePickerFormat.ShortDate;

        // Assert
        new DateTime(2017, 5, 25).ToString(pattern, CultureInfo.GetCultureInfo("en-US")).Should().Be("5.25.2017");
    }
}
