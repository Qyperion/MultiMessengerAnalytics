using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services.Diagnostics;

public class LoggingTelegramApiClientTests
{
    [Fact]
    public async Task SuccessfulCall_RecordsSuccess()
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();
        var client = new LoggingTelegramApiClient(new FakeTelegramApiClient(), recorder, "session-1234567890");

        // Act
        await client.GetUserConversations(CancellationToken.None);

        // Assert
        var record = recorder.Records.Should().ContainSingle().Subject;
        record.Operation.Should().Be("GetUserConversations");
        record.Status.Should().Be(ApiCallStatus.Success);
        record.Provider.Should().Be("Telegram");
        record.DurationMs.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task FloodWait_RecordsFloodWaitAndRethrows()
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();
        var stub = new FakeTelegramApiClient
        {
            OnGetUserConversations = () => Task.FromException<DtoUserConversations>(new Exception("FLOOD_WAIT_30")),
        };
        var client = new LoggingTelegramApiClient(stub, recorder, "session-1234567890");

        // Act
        var act = async () => await client.GetUserConversations(CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<Exception>();
        var record = recorder.Records.Should().ContainSingle().Subject;
        record.Status.Should().Be(ApiCallStatus.FloodWait);
        record.Detail.Should().Be("FLOOD_WAIT_30");
    }

    [Fact]
    public async Task GenericFailure_RecordsErrorAndRethrows()
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();
        var stub = new FakeTelegramApiClient
        {
            OnGetUserConversations = () => Task.FromException<DtoUserConversations>(new InvalidOperationException("boom")),
        };
        var client = new LoggingTelegramApiClient(stub, recorder, "session-1234567890");

        // Act
        var act = async () => await client.GetUserConversations(CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        var record = recorder.Records.Should().ContainSingle().Subject;
        record.Status.Should().Be(ApiCallStatus.Error);
        record.Detail.Should().Contain("boom");
    }

    [Fact]
    public async Task Cancellation_RecordsCanceledAndRethrows()
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();
        var stub = new FakeTelegramApiClient
        {
            OnGetUserConversations = () => Task.FromException<DtoUserConversations>(new OperationCanceledException()),
        };
        var client = new LoggingTelegramApiClient(stub, recorder, "session-1234567890");

        // Act
        var act = async () => await client.GetUserConversations(CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        recorder.Records.Should().ContainSingle().Subject.Status.Should().Be(ApiCallStatus.Canceled);
    }

    [Fact]
    public async Task AcceptPassword_DoesNotLogTheSecret()
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();
        var client = new LoggingTelegramApiClient(new FakeTelegramApiClient(), recorder, "session-1234567890");

        // Act
        await client.AcceptPassword("supersecret", TestContext.Current.CancellationToken);

        // Assert
        var record = recorder.Records.Should().ContainSingle().Subject;
        record.Operation.Should().Be("AcceptPassword");
        record.Parameters.Should().NotContain("supersecret");
        record.Parameters.Should().Contain("[redacted]");
    }

    [Fact]
    public async Task SendCode_MasksThePhoneNumber()
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();
        var client = new LoggingTelegramApiClient(new FakeTelegramApiClient(), recorder, "session-1234567890");

        // Act
        await client.SendCode("+380001234567", TestContext.Current.CancellationToken);

        // Assert
        var record = recorder.Records.Should().ContainSingle().Subject;
        record.Parameters.Should().Contain("phone=");
        record.Parameters.Should().NotContain("001234");
    }

    [Fact]
    public async Task Constructor_MasksSessionId()
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();
        var client = new LoggingTelegramApiClient(new FakeTelegramApiClient(), recorder, "session-1234567890");

        // Act
        await client.GetUserConversations(CancellationToken.None);

        // Assert
        var record = recorder.Records.Should().ContainSingle().Subject;
        record.SessionId.Should().NotContain("123456");
        record.SessionId.Should().EndWith("7890");
    }
}
