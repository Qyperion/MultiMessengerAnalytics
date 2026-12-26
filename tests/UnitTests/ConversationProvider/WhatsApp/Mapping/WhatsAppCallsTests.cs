using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

public class WhatsAppCallsTests
{
    private const string Encryption = "Messages and calls are end-to-end encrypted. Only people in this chat can read, listen to, or share them.";

    [Theory]
    [InlineData(WhatsAppCallKind.Voice, false, "43 sec", DtoCallType.AudioCall, 43, DtoCallDiscardReason.Hangup)]
    [InlineData(WhatsAppCallKind.Video, false, "2 min", DtoCallType.VideoCall, 120, DtoCallDiscardReason.Hangup)]
    [InlineData(WhatsAppCallKind.Voice, false, "2 hrs", DtoCallType.AudioCall, 7200, DtoCallDiscardReason.Hangup)]
    [InlineData(WhatsAppCallKind.Voice, false, "Answered on other device", DtoCallType.AudioCall, 0, DtoCallDiscardReason.Answered)]
    [InlineData(WhatsAppCallKind.Voice, false, "3 Std.", DtoCallType.AudioCall, 0, DtoCallDiscardReason.Answered)]
    [InlineData(WhatsAppCallKind.Video, false, "No answer", DtoCallType.VideoCall, 0, DtoCallDiscardReason.None)]
    [InlineData(WhatsAppCallKind.Video, false, "Ended", DtoCallType.VideoCall, 0, DtoCallDiscardReason.None)]
    [InlineData(WhatsAppCallKind.Voice, true, "Tap to call back", DtoCallType.AudioCall, 0, DtoCallDiscardReason.Missed)]
    [InlineData(WhatsAppCallKind.Voice, true, null, DtoCallType.AudioCall, 0, DtoCallDiscardReason.Missed)]
    [InlineData(WhatsAppCallKind.Voice, true, "Focus mode", DtoCallType.AudioCall, 0, DtoCallDiscardReason.Missed)]
    [InlineData(WhatsAppCallKind.Video, true, "12 min • 3 joined", DtoCallType.GroupCall, 720, DtoCallDiscardReason.Missed)]
    [InlineData(WhatsAppCallKind.Voice, false, "12 sec • 2 joined", DtoCallType.GroupCall, 12, DtoCallDiscardReason.Hangup)]
    [InlineData(WhatsAppCallKind.Group, false, "4 invited", DtoCallType.GroupCall, 0, DtoCallDiscardReason.None)]
    [InlineData(WhatsAppCallKind.Group, true, "4 invited", DtoCallType.GroupCall, 0, DtoCallDiscardReason.Missed)]
    public void Of_ACallLine_IsWhatItsWordsCameTo(
        WhatsAppCallKind kind, bool isMissed, string? outcome, DtoCallType type, int duration, DtoCallDiscardReason reason)
    {
        // Act
        var call = WhatsAppCalls.Of(new WhatsAppCall(kind, isMissed, outcome));

        // Assert
        call.Should().Be(new DtoCall { Type = type, Duration = duration, DiscardReason = reason });
    }

    [Fact]
    public async Task ReadAsync_AnIPhoneChatInALanguageThatKnowsItsCalls_WritesThem_AndTheirCallersAreMembers()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var file = Archive(("_chat.txt", Utf8(IPhoneLines(
            $"[19.11.26, 20:20:00] Weekend hike: {Lrm}{Encryption}",
            "[19.11.26, 20:21:47] Alex: hi",
            "[19.11.26, 20:21:58] Ostap: hello",
            $"[19.11.26, 20:22:10] Ostap: {Lrm}Voice call, {Lrm}43 sec",
            $"[19.11.26, 20:23:00] Daria: {Lrm}Missed video call, {Lrm}Tap to call back"))));

        // Act
        var summary = await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(file), new ExportFile("Weekend hike.zip", TestTimeZones.Kyiv), sink,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var chat = sink.Completed.Single();
        chat.Chat!.Data.Should().HaveFlag(ProviderData.Calls | ProviderData.CallKinds | ProviderData.CallDurations);
        summary.Messages.Should().Be(4);
        summary.UnreadCalls.Should().Be(0);
        var daria = chat.Participants.Should().ContainSingle(person => person.FullName == "Daria").Subject;
        sink.Started.Single().Messages.Select(message => (message.FromId == daria.Id.Id, message.Call.Type, message.Call.Duration)).Should().Equal(
            (false, DtoCallType.None, 0),
            (false, DtoCallType.None, 0),
            (false, DtoCallType.AudioCall, 43),
            (true, DtoCallType.VideoCall, 0));
    }

    [Fact]
    public async Task ReadAsync_AnAndroidChat_WritesNoCall_ListsNone_AndCountsItsCallsUnread_AmongTheLinesOfTheService()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var file = Archive((AndroidTextName, Utf8(Lines(
            "19.11.26, 20:20 - Messages and calls are end-to-end encrypted. Tap to learn more.",
            "19.11.26, 20:21 - Alex: hi",
            "19.11.26, 20:22 - Alex: Missed voice call"))));

        // Act
        var summary = await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(file), new ExportFile("Alex.zip", TestTimeZones.Kyiv), sink,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        sink.Completed.Single().Dialog!.Data.Should().NotHaveFlag(ProviderData.Calls, "Android writes only the calls someone missed");
        sink.Started.Single().Messages.Should().ContainSingle().Which.Call.Type.Should().Be(DtoCallType.None);
        summary.Should().BeEquivalentTo(new { UnreadCalls = 1, ServiceLines = 2 }, options => options.ExcludingMissingMembers());
    }
}
