using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

using System.Net.Sockets;

using TL;

using WTelegram;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services.Diagnostics;

public class TelegramErrorClassifierTests
{
    [Fact]
    public void Classify_Cancellation_ReturnsCanceled()
    {
        // Arrange & Act
        var (status, detail) = TelegramErrorClassifier.Classify(new OperationCanceledException());

        // Assert
        status.Should().Be(ApiCallStatus.Canceled);
        detail.Should().BeNull();
    }

    [Fact]
    public void Classify_FloodWait_ReturnsFloodWaitWithToken()
    {
        // Arrange & Act
        var (status, detail) = TelegramErrorClassifier.Classify(new Exception("FLOOD_WAIT_30"));

        // Assert
        status.Should().Be(ApiCallStatus.FloodWait);
        detail.Should().Be("FLOOD_WAIT_30");
    }

    [Fact]
    public void Classify_FloodWaitInInnerException_IsDetected()
    {
        // Arrange
        var exception = new Exception("outer", new Exception("FLOOD_WAIT_9"));

        // Act
        var (status, detail) = TelegramErrorClassifier.Classify(exception);

        // Assert
        status.Should().Be(ApiCallStatus.FloodWait);
        detail.Should().Be("FLOOD_WAIT_9");
    }

    [Fact]
    public void Classify_GenericException_ReturnsError()
    {
        // Arrange & Act
        var (status, detail) = TelegramErrorClassifier.Classify(new InvalidOperationException("boom"));

        // Assert
        status.Should().Be(ApiCallStatus.Error);
        detail.Should().Contain("boom");
        detail.Should().Contain(nameof(InvalidOperationException));
    }

    [Theory]
    [InlineData("FLOOD_WAIT_42", true)]
    [InlineData("rpc error FLOOD_WAIT occurred", true)]
    [InlineData("flood_wait_5", true)]
    [InlineData("no wait here", false)]
    [InlineData("", false)]
    public void IsFloodWait_MatchesTokenCaseInsensitively(string message, bool expected)
    {
        // Act & Assert
        TelegramErrorClassifier.IsFloodWait(new Exception(message)).Should().Be(expected);
    }

    [Fact]
    public void IsFloodWait_RpcExceptionPlaceholderMessage_IsFloodWait()
    {
        // Act & Assert
        TelegramErrorClassifier.IsFloodWait(new RpcException(420, "FLOOD_WAIT_X", 42)).Should().BeTrue();
    }

    [Fact]
    public void FloodWaitDelaySeconds_RpcException_HonorsXField()
    {
        // Act & Assert
        TelegramErrorClassifier.FloodWaitDelaySeconds(new RpcException(420, "FLOOD_WAIT_X", 42)).Should().Be(42);
    }

    [Fact]
    public void FloodWaitDelaySeconds_RpcExceptionWithoutX_DefaultsToOne()
    {
        // Act & Assert
        TelegramErrorClassifier.FloodWaitDelaySeconds(new RpcException(420, "FLOOD_WAIT_X", 0)).Should().Be(1);
    }

    [Fact]
    public void FloodWaitDelaySeconds_NonRpcException_DefaultsToOne()
    {
        // The seconds live in RpcException.X; a formatted message is not parsed here, so the retry defaults to one second.

        // Act & Assert
        TelegramErrorClassifier.FloodWaitDelaySeconds(new Exception("FLOOD_WAIT_30")).Should().Be(1);
    }

    [Theory]
    [InlineData("AUTH_KEY_UNREGISTERED")]
    [InlineData("AUTH_KEY_INVALID")]
    [InlineData("SESSION_REVOKED")]
    [InlineData("SESSION_EXPIRED")]
    [InlineData("USER_DEACTIVATED")]
    [InlineData("rpc error: session_revoked reported")]
    public void IsAuthRevoked_CanonicalTokens_AreRevoked(string message)
    {
        // Act & Assert
        TelegramErrorClassifier.IsAuthRevoked(new Exception(message)).Should().BeTrue();
    }

    [Theory]
    [InlineData("PHONE_CODE_INVALID")]
    [InlineData("FLOOD_WAIT_5")]
    [InlineData("")]
    public void IsAuthRevoked_UnrelatedMessages_AreNotRevoked(string message)
    {
        // Act & Assert
        TelegramErrorClassifier.IsAuthRevoked(new Exception(message)).Should().BeFalse();
    }

    [Fact]
    public void IsAuthRevoked_MixedCaseToken_IsRevoked()
    {
        // Act & Assert
        TelegramErrorClassifier.IsAuthRevoked(new Exception("Auth_Key_Invalid")).Should().BeTrue();
    }

    [Fact]
    public void Classify_RpcExceptionFloodWait_ReadsSecondsFromXField()
    {
        // Arrange & Act
        var (status, detail) = TelegramErrorClassifier.Classify(new RpcException(420, "FLOOD_WAIT_X", 55));

        // Assert
        status.Should().Be(ApiCallStatus.FloodWait);
        detail.Should().Be("FLOOD_WAIT_55");
    }

    [Fact]
    public void Classify_RpcExceptionNonFlood_ReturnsError()
    {
        // Arrange & Act
        var (status, detail) = TelegramErrorClassifier.Classify(new RpcException(400, "PHONE_CODE_INVALID", 0));

        // Assert
        status.Should().Be(ApiCallStatus.Error);
        detail.Should().Contain("PHONE_CODE_INVALID");
    }

    [Fact]
    public void FloodWaitDelaySeconds_RpcExceptionNegativeX_DefaultsToOne()
    {
        // Act & Assert
        TelegramErrorClassifier.FloodWaitDelaySeconds(new RpcException(420, "FLOOD_WAIT_X", -5)).Should().Be(1);
    }

    [Fact]
    public void AsProviderFailure_AFloodWaitWithItsLength_IsThrottlingForThatLong()
    {
        // Arrange
        var answer = new RpcException(420, "FLOOD_WAIT_X", 42);

        // Act
        var failure = TelegramErrorClassifier.AsProviderFailure(answer, "Telegram");

        // Assert
        var throttled = failure.Should().BeOfType<ProviderThrottledException>().Subject;
        throttled.RetryAfter.Should().Be(TimeSpan.FromSeconds(42));
        throttled.MessengerName.Should().Be("Telegram");
        throttled.InnerException.Should().BeSameAs(answer);
        throttled.Message.Should().Be(answer.Message);
    }

    [Fact]
    public void AsProviderFailure_AFloodWaitThatDoesNotSayHowLong_IsThrottlingOfUnknownLength()
    {
        // Act
        var failure = TelegramErrorClassifier.AsProviderFailure(new RpcException(420, "FLOOD_WAIT"), "Telegram");

        // Assert
        failure.Should().BeOfType<ProviderThrottledException>().Which.RetryAfter.Should().BeNull();
    }

    public static TheoryData<Exception> FaultsOfTheConnection() =>
    [
        new WTException("Connection shut down"),
        new SocketException((int)SocketError.NetworkUnreachable),
        new IOException("Unable to read data from the transport connection"),
        new TaskCanceledException("The client canceled what it was sending"),
    ];

    [Theory]
    [MemberData(nameof(FaultsOfTheConnection))]
    public void AsProviderFailure_AFaultOfTheConnection_IsWorthAnotherTry(Exception fault)
    {
        // Act
        var failure = TelegramErrorClassifier.AsProviderFailure(fault, "Telegram");

        // Assert
        failure.Should().BeOfType<TransientProviderException>().Which.InnerException.Should().BeSameAs(fault);
    }

    [Theory]
    [InlineData(500, "RPC_CALL_FAIL")]
    [InlineData(503, "SERVICE_UNAVAILABLE")]
    [InlineData(-503, "Timeout")]
    [InlineData(429, "Transport flood")]
    public void AsProviderFailure_TroubleAtTelegramItself_IsWorthAnotherTry(int code, string error)
    {
        // Arrange
        var answer = new RpcException(code, error);

        // Act
        var failure = TelegramErrorClassifier.AsProviderFailure(answer, "Telegram");

        // Assert
        failure.Should().BeOfType<TransientProviderException>().Which.InnerException.Should().BeSameAs(answer);
    }

    [Fact]
    public void AsProviderFailure_AFaultOfTheClientOverAFloodWait_IsThrottlingForThatLong()
    {
        // Arrange
        var fault = new WTException("The request failed", new RpcException(420, "FLOOD_WAIT_X", 17));

        // Act
        var failure = TelegramErrorClassifier.AsProviderFailure(fault, "Telegram");

        // Assert
        failure.Should().BeOfType<ProviderThrottledException>().Which.RetryAfter.Should().Be(TimeSpan.FromSeconds(17));
    }

    [Theory]
    [InlineData("AUTH_KEY_UNREGISTERED")]
    [InlineData("AUTH_KEY_INVALID")]
    [InlineData("AUTH_KEY_DUPLICATED", 406)]
    [InlineData("SESSION_REVOKED")]
    [InlineData("SESSION_EXPIRED")]
    [InlineData("USER_DEACTIVATED")]
    [InlineData("Auth key not found", 404)]
    public void AsProviderFailure_AnAnswerThatTheSessionIsOver_EndsTheSession(string answered, int code = 401)
    {
        // Arrange
        var answer = new RpcException(code, answered);

        // Act
        var failure = TelegramErrorClassifier.AsProviderFailure(answer, "Telegram");

        // Assert
        var ended = failure.Should().BeOfType<ProviderSessionEndedException>().Subject;
        ended.MessengerName.Should().Be("Telegram");
        ended.InnerException.Should().BeSameAs(answer);
    }

    [Fact]
    public void AsProviderFailure_AFaultOfTheClientNamingTheSessionsEnd_EndsTheSession()
    {
        // Act
        var failure = TelegramErrorClassifier.AsProviderFailure(new WTException("AUTH_KEY_UNREGISTERED"), "Telegram");

        // Assert
        failure.Should().BeOfType<ProviderSessionEndedException>();
    }

    [Fact]
    public void AsProviderFailure_AKeyForgottenWhereAFileLies_EndsNoSession()
    {
        // Act
        var failure = TelegramErrorClassifier.AsProviderFailure(new RpcException(404, "Auth key not found"), "Telegram", isOfAFile: true);

        // Assert
        failure.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(FailuresThatStandAsGiven))]
    public void AsProviderFailure_AFailureThatIsNeither_StandsAsGiven(Exception exception)
    {
        // Act
        var failure = TelegramErrorClassifier.AsProviderFailure(exception, "Telegram");

        // Assert
        failure.Should().BeNull();
    }

    public static TheoryData<Exception> FailuresThatStandAsGiven() =>
    [
        new RpcException(400, "CHANNEL_PRIVATE"),
        new InvalidOperationException("boom"),
    ];
}
