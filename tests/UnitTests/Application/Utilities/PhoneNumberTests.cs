using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("380001234567", "+380001234567")]
    [InlineData("+15550100000", "+15550100000")]
    [InlineData("", "")]
    public void International_LeadsTheDigitsWithAPlus_AndKeepsAHiddenNumberEmpty(string phone, string expected)
    {
        // Act & Assert
        PhoneNumber.International(phone).Should().Be(expected);
    }

    [Theory]
    [InlineData("380001234515", "+380 •• ••• •• 15")]
    [InlineData("+380001234515", "+380 •• ••• •• 15")]
    [InlineData("15550100042", "+1 •• ••• •• 42")]
    [InlineData("79001234507", "+7 •• ••• •• 07")]
    [InlineData("4915112345678", "+49 •• ••• •• 78")]
    [InlineData("88812345698", "+888 •• ••• •• 98")]
    public void Masked_KeepsTheCallingCodeAndTheLastTwoDigits(string phone, string expected)
    {
        // Act & Assert
        PhoneNumber.Masked(phone).Should().Be(expected);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("380123", "+380 •• ••• ••")]
    public void Masked_ShowsNoDigitsOfANumberTooShortToHideTheRest(string phone, string expected)
    {
        // Act & Assert
        PhoneNumber.Masked(phone).Should().Be(expected);
    }
}
