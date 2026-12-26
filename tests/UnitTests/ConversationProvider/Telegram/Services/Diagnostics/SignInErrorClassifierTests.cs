using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services.Diagnostics;

public class SignInErrorClassifierTests
{
    [Theory]
    [InlineData("PHONE_NUMBER_INVALID", SignInRejection.InvalidPhone)]
    [InlineData("PHONE_NUMBER_UNOCCUPIED", SignInRejection.InvalidPhone)]
    [InlineData("PHONE_NUMBER_BANNED", SignInRejection.BannedPhone)]
    [InlineData("PHONE_CODE_EXPIRED", SignInRejection.CodeExpired)]
    [InlineData("PHONE_NUMBER_FLOOD", SignInRejection.TooManyAttempts)]
    [InlineData("PHONE_PASSWORD_FLOOD", SignInRejection.TooManyAttempts)]
    [InlineData("API_ID_INVALID", SignInRejection.InvalidApiCredentials)]
    [InlineData("API_ID_PUBLISHED_FLOOD", SignInRejection.InvalidApiCredentials)]
    public void Classify_KnownSignInError_NamesTheReason(string error, SignInRejection expected)
    {
        // Arrange
        var exception = new RpcException(400, error, 0);

        // Act
        var rejection = SignInErrorClassifier.Classify(exception);

        // Assert
        rejection.Should().NotBeNull();
        rejection.Reason.Should().Be(expected);
        rejection.InnerException.Should().BeSameAs(exception);
    }

    [Fact]
    public void Classify_FloodWait_CarriesTheWaitFromTheXField()
    {
        // Act
        var rejection = SignInErrorClassifier.Classify(new RpcException(420, "FLOOD_WAIT_X", 1_380));

        // Assert
        rejection.Should().NotBeNull();
        rejection.Reason.Should().Be(SignInRejection.TooManyAttempts);
        rejection.RetryAfter.Should().Be(TimeSpan.FromMinutes(23));
    }

    [Fact]
    public void Classify_FloodWaitWithoutSeconds_HasNoRetryAfter()
    {
        // Act
        var rejection = SignInErrorClassifier.Classify(new RpcException(420, "FLOOD_WAIT_X", 0));

        // Assert
        rejection.Should().NotBeNull();
        rejection.Reason.Should().Be(SignInRejection.TooManyAttempts);
        rejection.RetryAfter.Should().BeNull();
    }

    [Theory]
    [InlineData("PHONE_NUMBER_FLOOD")]
    [InlineData("PHONE_PASSWORD_FLOOD")]
    public void Classify_FloodWithoutAWait_HasNoRetryAfter(string error)
    {
        // Act
        var rejection = SignInErrorClassifier.Classify(new RpcException(400, error, 0));

        // Assert
        rejection.Should().NotBeNull();
        rejection.RetryAfter.Should().BeNull();
    }

    [Theory]
    [InlineData("PHONE_CODE_INVALID")]
    [InlineData("PASSWORD_HASH_INVALID")]
    [InlineData("AUTH_RESTART")]
    public void Classify_OtherError_IsNotARejection(string error)
    {
        // Act & Assert
        SignInErrorClassifier.Classify(new RpcException(400, error, 0)).Should().BeNull();
    }

    [Theory]
    [InlineData("name", "new account sign-up")]
    [InlineData("email", "email address")]
    [InlineData("email_verification_code", "email code")]
    [InlineData("something_new", "something_new")]
    [InlineData(null, null)]
    public void UnsupportedStep_WordsTheStepForPeople(string? loginStep, string? expected)
    {
        // Act
        var rejection = SignInErrorClassifier.UnsupportedStep(loginStep);

        // Assert
        rejection.Reason.Should().Be(SignInRejection.UnsupportedStep);
        rejection.Step.Should().Be(expected);
    }
}
