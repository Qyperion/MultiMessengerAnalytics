using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class SignInInputTests
{
    [Theory]
    [InlineData("380001234567", "380001234567")]
    [InlineData("+380 00 123 45 67", "380001234567")]
    [InlineData("+380-00-123-45-67", "380001234567")]
    [InlineData("00380 00 123 45 67", "380001234567")]
    [InlineData("+1 (555) 010.0000", "15550100000")]
    [InlineData("(095) 123-45-67", "0951234567")]
    [InlineData("+38 (095) 11-22 333", "380951122333")]
    public void PhoneDigits_DropsSeparatorsAndTheInternationalPrefix(string raw, string expected)
    {
        // Act & Assert
        SignInInput.PhoneDigits(raw).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1234")]
    [InlineData("1234567890123456")]
    [InlineData("380 00 123 45 6x")]
    [InlineData("380+001234567")]
    public void PhoneDigits_RejectsAnythingButEightToFifteenDigits(string? raw)
    {
        // Act & Assert
        SignInInput.PhoneDigits(raw).Should().BeNull();
    }

    [Theory]
    [InlineData("04712", 5, "04712")]
    [InlineData("00000", 5, "00000")]
    [InlineData("123456", 6, "123456")]
    [InlineData("12 345", 5, "12345")]
    [InlineData(" 12345 ", 5, "12345")]
    [InlineData("0123", 4, "0123")]
    [InlineData("01 23", 4, "0123")]
    public void CodeDigits_OfAToldLength_KeepsLeadingZerosAndDropsSpaces(string raw, int length, string expected)
    {
        // Act & Assert
        SignInInput.CodeDigits(raw, length).Should().Be(expected);
    }

    [Theory]
    [InlineData("012", 4)]
    [InlineData("01234", 4)]
    [InlineData("0471", 5)]
    [InlineData("047123", 5)]
    [InlineData("0471x", 5)]
    [InlineData("12-345", 5)]
    [InlineData("12345", 6)]
    public void CodeDigits_OfAToldLength_TakesOnlyThatManyDigits(string raw, int length)
    {
        // Act & Assert
        SignInInput.CodeDigits(raw, length).Should().BeNull();
    }

    [Theory]
    [InlineData("7", "7")]
    [InlineData("0123", "0123")]
    [InlineData("1234567", "1234567")]
    [InlineData(" 04 712 ", "04712")]
    public void CodeDigits_OfAnUntoldLength_TakesAnyDigits(string raw, string expected)
    {
        // Act & Assert
        SignInInput.CodeDigits(raw, length: null).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12a45")]
    [InlineData("١٢٣٤٥")]
    public void CodeDigits_OfAnUntoldLength_TakesNothingButAsciiDigits(string? raw)
    {
        // Act & Assert
        SignInInput.CodeDigits(raw, length: null).Should().BeNull();
    }

    [Theory]
    [InlineData("Apple", "Apple")]
    [InlineData("  blue Sky river  ", "blue Sky river")]
    [InlineData("two  spaces", "two  spaces")]
    public void CodeText_KeepsTheCaseAndTheSpacesInside(string raw, string expected)
    {
        // Act & Assert
        SignInInput.CodeText(raw).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CodeText_Empty_IsNoCode(string? raw)
    {
        // Act & Assert
        SignInInput.CodeText(raw).Should().BeNull();
    }
}
