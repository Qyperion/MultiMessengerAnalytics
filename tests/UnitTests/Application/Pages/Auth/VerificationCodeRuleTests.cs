using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Auth;

public class VerificationCodeRuleTests
{
    private static readonly CodeDelivery MissedCall = new(CodeChannel.Call, CodeLength: 4);
    private static readonly CodeDelivery SmsWord = new(CodeChannel.Sms, CodeLength: null) { CodeIsText = true };

    [Theory]
    [InlineData("0123", true)]
    [InlineData("01 23", true)]
    [InlineData("012", false)]
    [InlineData("01234", false)]
    [InlineData("012x", false)]
    [InlineData(null, false)]
    public void IsComplete_OfAToldLength_HoldsOnlyAtThatLength(string? raw, bool expected)
    {
        // Act & Assert
        VerificationCodeRule.For(MissedCall).IsComplete(raw).Should().Be(expected);
    }

    [Theory]
    [InlineData("0123")]
    [InlineData("Apple")]
    public void IsComplete_WithoutALength_WaitsForEnter(string raw)
    {
        // Arrange
        CodeDelivery?[] deliveries = [null, new(CodeChannel.App, CodeLength: null), SmsWord];

        // Act & Assert
        deliveries.Should().OnlyContain(delivery => !VerificationCodeRule.For(delivery).IsComplete(raw));
    }

    [Fact]
    public void For_ACodeOfWords_TakesTextAndNoLength()
    {
        // Act
        var rule = VerificationCodeRule.For(SmsWord with { CodeLength = 5 });

        // Assert
        rule.Should().Be(new VerificationCodeRule(Length: null, IsText: true));
    }

    [Fact]
    public void HintAndMessage_FollowTheRule()
    {
        // Arrange
        var fourDigits = VerificationCodeRule.For(MissedCall);
        var untoldDigits = VerificationCodeRule.For(null);
        var words = VerificationCodeRule.For(SmsWord);

        // Act & Assert
        fourDigits.Hint.Should().Contain("4 digits");
        fourDigits.Message.Should().Be("Enter the 4-digit code you were sent.");
        untoldDigits.Hint.Should().Be("Type the code and press Enter.");
        untoldDigits.Message.Should().Be("Enter the digits of the code you were sent.");
        words.Hint.Should().Contain("word or a phrase");
        words.Message.Should().Be("Enter the word or phrase from the SMS.");
    }
}
