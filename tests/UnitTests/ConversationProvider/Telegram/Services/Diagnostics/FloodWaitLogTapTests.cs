using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Serilog.Events;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services.Diagnostics;

public class FloodWaitLogTapTests
{
    private const int WarningLevel = 3;

    [Fact]
    public void AFloodTheClientWaitsOut_IsRecorded_WithTheCallInFlightAndItsLength()
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();

        // Act
        FloodWaitLogTap.Handle(
            recorder, retryThresholdSeconds: 30, () => "GetHistoryPage", WarningLevel, "RpcError 420 FLOOD_WAIT_17 messages.GetHistory");

        // Assert
        recorder.Records.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Operation = "GetHistoryPage",
            Status = ApiCallStatus.FloodWait,
            Detail = "FLOOD_WAIT_17",
            DurationMs = 17_000L,
        });
    }

    [Theory]
    [InlineData(0, 17)]
    [InlineData(30, 17)]
    [InlineData(0, 90)]
    public void AFloodOutsideAnyRecordedCall_IsRecordedWhateverItsLength_WithItsMethod(int retryThresholdSeconds, int waitSeconds)
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();

        // Act
        FloodWaitLogTap.Handle(
            recorder, retryThresholdSeconds, () => null, WarningLevel, $"RpcError 420 FLOOD_WAIT_{waitSeconds} users.GetUsers");

        // Assert
        recorder.Records.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Operation = "users.GetUsers",
            Status = ApiCallStatus.FloodWait,
            Detail = $"FLOOD_WAIT_{waitSeconds}",
        });
    }

    [Theory]
    [InlineData(4, "RpcError 303 PHONE_MIGRATE_4 auth.SendCode", LogEventLevel.Debug)]
    [InlineData(4, "RpcError 401 SESSION_PASSWORD_NEEDED auth.SignIn", LogEventLevel.Information)]
    [InlineData(3, "A verification code has been sent via App", LogEventLevel.Information)]
    [InlineData(0, "Sending", LogEventLevel.Verbose)]
    [InlineData(1, "Receiving", LogEventLevel.Debug)]
    [InlineData(2, "Connected to DC 2", LogEventLevel.Debug)]
    [InlineData(WarningLevel, "Disposing the client", LogEventLevel.Warning)]
    [InlineData(4, "An exception occured in the reactor", LogEventLevel.Error)]
    public void AMessageOfTheClient_IsLoggedAsImportantAsItIsToTheApp(int level, string message, LogEventLevel expected)
    {
        // Act
        var logged = FloodWaitLogTap.ResolveLevel(level, message);

        // Assert
        logged.Should().Be(expected);
    }

    [Fact]
    public void ARecorderThatFails_DoesNotDisturbTheCallThatWaits()
    {
        // Act
        var act = () => FloodWaitLogTap.Handle(
            new RecordingApiCallRecorder(), retryThresholdSeconds: 30, () => throw new InvalidOperationException(), WarningLevel, "FLOOD_WAIT_17");

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void AFloodThatNamesNoMethod_IsRecordedAsOne()
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();

        // Act
        FloodWaitLogTap.Handle(recorder, retryThresholdSeconds: 0, () => null, WarningLevel, "FLOOD_WAIT_17");

        // Assert
        recorder.Records.Should().ContainSingle().Which.Operation.Should().Be("(flood wait)");
    }

    [Theory]
    [InlineData(0, 17)]
    [InlineData(30, 60)]
    public void AFloodTheClientThrows_IsLeftToTheRecordOfItsCall(int retryThresholdSeconds, int waitSeconds)
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();

        // Act
        FloodWaitLogTap.Handle(
            recorder, retryThresholdSeconds, () => "GetHistoryPage", WarningLevel, $"RpcError 420 FLOOD_WAIT_{waitSeconds} messages.GetHistory");

        // Assert
        recorder.Records.Should().BeEmpty();
    }
}
