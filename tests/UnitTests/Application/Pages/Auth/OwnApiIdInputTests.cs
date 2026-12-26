using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.ConversationProvider;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Auth;

public class OwnApiIdInputTests
{
    private const string Hash = "0123456789abcdef0123456789ABCDEF";

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("  ", " ")]
    public void Check_BothFieldsEmpty_PassesWithTheAppsPair(string? apiId, string? apiHash)
    {
        // Act
        var check = new OwnApiIdInput { ApiId = apiId, ApiHash = apiHash }.Check();

        // Assert
        check.IsValid.Should().BeTrue();
        check.Credentials.Should().BeNull();
    }

    [Fact]
    public void Check_BothFieldsValid_GivesThePairTrimmed()
    {
        // Act
        var check = new OwnApiIdInput { ApiId = " 1234567 ", ApiHash = $" {Hash} " }.Check();

        // Assert
        check.IsValid.Should().BeTrue();
        check.Credentials.Should().Be(new ApiCredentials(1234567, Hash));
    }

    [Fact]
    public void Check_OnlyTheApiId_AsksForTheHash()
    {
        // Act
        var check = new OwnApiIdInput { ApiId = "1234567" }.Check();

        // Assert
        check.IsValid.Should().BeFalse();
        check.Credentials.Should().BeNull();
        check.ApiIdError.Should().BeNull();
        check.ApiHashError.Should().Be(OwnApiIdInput.ApiHashMissing);
    }

    [Fact]
    public void Check_OnlyTheHash_AsksForTheApiId()
    {
        // Act
        var check = new OwnApiIdInput { ApiHash = Hash }.Check();

        // Assert
        check.IsValid.Should().BeFalse();
        check.ApiIdError.Should().Be(OwnApiIdInput.ApiIdMissing);
        check.ApiHashError.Should().BeNull();
    }

    [Theory]
    [InlineData("12a4567")]
    [InlineData("-1234567")]
    [InlineData("1 234 567")]
    [InlineData("0")]
    [InlineData("99999999999")]
    public void Check_ApiIdNotAPositiveNumber_SaysItIsANumber(string apiId)
    {
        // Act
        var check = new OwnApiIdInput { ApiId = apiId, ApiHash = Hash }.Check();

        // Assert
        check.ApiIdError.Should().Be(OwnApiIdInput.ApiIdFormat);
        check.ApiHashError.Should().BeNull();
        check.Credentials.Should().BeNull();
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcde")]
    [InlineData("0123456789abcdef0123456789abcdef0")]
    [InlineData("0123456789abcdef0123456789abcdeg")]
    public void Check_HashNot32HexDigits_SaysWhatAHashIs(string apiHash)
    {
        // Act
        var check = new OwnApiIdInput { ApiId = "1234567", ApiHash = apiHash }.Check();

        // Assert
        check.ApiIdError.Should().BeNull();
        check.ApiHashError.Should().Be(OwnApiIdInput.ApiHashFormat);
        check.Credentials.Should().BeNull();
    }

    [Fact]
    public void Check_BothFieldsWrong_NamesBoth()
    {
        // Act
        var check = new OwnApiIdInput { ApiId = "abc", ApiHash = "xyz" }.Check();

        // Assert
        check.ApiIdError.Should().Be(OwnApiIdInput.ApiIdFormat);
        check.ApiHashError.Should().Be(OwnApiIdInput.ApiHashFormat);
    }
}
