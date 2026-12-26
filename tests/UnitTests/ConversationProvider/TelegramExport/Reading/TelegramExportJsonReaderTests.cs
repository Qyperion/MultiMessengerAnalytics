using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport.Reading;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport.Reading;

public class TelegramExportJsonReaderTests
{
    private static readonly string TwoChats = TelegramExportJson.Full(
        TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner",
            TelegramExportJson.Message(1, TelegramExportJson.OwnerId, extra: "\"text\": \"hi\""),
            TelegramExportJson.Message(2, TelegramExportJson.PartnerId, extra: "\"text\": \"hello\""))
        + "," + TelegramExportJson.Chat("private_group", 3003, "Team", TelegramExportJson.Message(7, TelegramExportJson.OwnerId)),
        leftChats: TelegramExportJson.Chat("private_channel", 4004, "Old news", TelegramExportJson.Message(9, TelegramExportJson.OwnerId)));

    [Fact]
    public async Task ReadAsync_FullExport_ReportsOwnerThenEachChatWithItsMessages()
    {
        // Arrange
        var events = new RecordingTelegramExportEvents();
        using var stream = TelegramExportJson.Stream(TwoChats);
        var reader = new TelegramExportJsonReader(stream);

        // Act
        await reader.ReadAsync(events, TestContext.Current.CancellationToken);

        // Assert
        events.Log.Should().Equal(
            "owner 1001",
            "begin personal_chat 2002 Pat Partner", "message 1 hi", "message 2 hello", "end",
            "begin private_group 3003 Team", "message 7", "end",
            "begin private_channel 4004 Old news left", "message 9", "end");
        reader.BytesConsumed.Should().Be(stream.Length);
    }

    [Fact]
    public async Task ReadAsync_ChatTurnedDown_NeverDeliversItsMessages()
    {
        // Arrange
        var events = new RecordingTelegramExportEvents { Accepts = header => !header.IsLeft && header.Type != "private_group" };
        using var stream = TelegramExportJson.Stream(TwoChats);

        // Act
        await new TelegramExportJsonReader(stream).ReadAsync(events, TestContext.Current.CancellationToken);

        // Assert
        events.Log.Should().Equal(
            "owner 1001",
            "begin personal_chat 2002 Pat Partner", "message 1 hi", "message 2 hello", "end",
            "begin private_group 3003 Team",
            "begin private_channel 4004 Old news left");
    }

    [Fact]
    public async Task ReadAsync_SingleChatExport_TakesTheRootForTheChat()
    {
        // Arrange
        var events = new RecordingTelegramExportEvents();
        using var stream = TelegramExportJson.Stream(
            TelegramExportJson.Chat("private_group", 3003, "Team", TelegramExportJson.Message(1, 5), TelegramExportJson.Message(2, 6)));

        // Act
        await new TelegramExportJsonReader(stream).ReadAsync(events, TestContext.Current.CancellationToken);

        // Assert
        events.Log.Should().Equal("begin private_group 3003 Team", "message 1", "message 2", "end");
    }

    [Fact]
    public async Task ReadAsync_ChatHeaderAfterItsMessages_StillBeginsTheChatWithItsHeader()
    {
        // Arrange
        var events = new RecordingTelegramExportEvents();
        var chat = $$"""{ "messages": [ {{TelegramExportJson.Message(1, 5)}}, {{TelegramExportJson.Message(2, 6)}} ], "id": 3003, "extra": [ 1 ], "type": "private_group", "name": "Team" }""";
        using var stream = TelegramExportJson.Stream(TelegramExportJson.Full(chat, owner: null));

        // Act
        await new TelegramExportJsonReader(stream).ReadAsync(events, TestContext.Current.CancellationToken);

        // Assert
        events.Log.Should().Equal("begin private_group 3003 Team", "message 1", "message 2", "end");
    }

    [Fact]
    public async Task ReadAsync_ExportWithoutChats_ReportsNothing()
    {
        // Arrange
        var events = new RecordingTelegramExportEvents();
        using var stream = TelegramExportJson.Stream(TelegramExportJson.Full(string.Empty, owner: null));

        // Act
        await new TelegramExportJsonReader(stream).ReadAsync(events, TestContext.Current.CancellationToken);

        // Assert
        events.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_ChatWithoutMessagesKey_IsAnEmptyChat()
    {
        // Arrange
        var events = new RecordingTelegramExportEvents();
        using var stream = TelegramExportJson.Stream(TelegramExportJson.Full("""{ "name": "Quiet", "type": "private_group", "id": 5 }""", owner: null));

        // Act
        await new TelegramExportJsonReader(stream).ReadAsync(events, TestContext.Current.CancellationToken);

        // Assert
        events.Log.Should().Equal("begin private_group 5 Quiet", "end");
    }

    [Theory]
    [InlineData(1, 16)]
    [InlineData(3, 16)]
    [InlineData(7, 64)]
    [InlineData(4096, 32)]
    public async Task ReadAsync_BufferSmallerThanAMessage_ReadsEscapesAndSurrogatePairsIntact(int bytesPerRead, int bufferSize)
    {
        // Arrange
        const string text = "quote \" slash \\ tab \t é 😀 \U0001F9D1‍\U0001F4BB";
        var escaped = "\"quote \\\" slash \\\\ tab \\t \\u00e9 \\ud83d\\ude00 \U0001F9D1‍\U0001F4BB\"";
        var events = new RecordingTelegramExportEvents();
        var json = TelegramExportJson.Full(TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat \"P\" Partner",
            TelegramExportJson.Message(1, TelegramExportJson.OwnerId, extra: $"\"text\": {escaped}"),
            TelegramExportJson.Message(2, TelegramExportJson.PartnerId, extra: $"\"text\": {escaped}")));
        using var stream = new TricklingStream(Encoding.UTF8.GetBytes(json), bytesPerRead);

        // Act
        await new TelegramExportJsonReader(stream, bufferSize).ReadAsync(events, TestContext.Current.CancellationToken);

        // Assert
        events.Log.Should().Equal(
            "owner 1001", "begin personal_chat 2002 Pat \"P\" Partner", $"message 1 {text}", $"message 2 {text}", "end");
    }

    [Fact]
    public async Task ReadAsync_FileWithByteOrderMark_IsRead()
    {
        // Arrange
        var events = new RecordingTelegramExportEvents();
        var json = TelegramExportJson.Chat("private_group", 3003, "Team", TelegramExportJson.Message(1, 5));
        using var stream = new MemoryStream([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(json)]);

        // Act
        await new TelegramExportJsonReader(stream).ReadAsync(events, TestContext.Current.CancellationToken);

        // Assert
        events.Log.Should().Equal("begin private_group 3003 Team", "message 1", "end");
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(0.8)]
    public async Task ReadAsync_FileCutOffInsideAChat_ReportsDamageAndNamesTheChat(double keptShare)
    {
        // Arrange
        var messages = Enumerable.Range(1, 50).Select(id => TelegramExportJson.Message(id, TelegramExportJson.PartnerId)).ToArray();
        var json = TelegramExportJson.Full(TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", messages), owner: null);
        var bytes = Encoding.UTF8.GetBytes(json);
        using var stream = new MemoryStream(bytes, 0, (int)(bytes.Length * keptShare));

        // Act
        var act = () => new TelegramExportJsonReader(stream).ReadAsync(new RecordingTelegramExportEvents(), TestContext.Current.CancellationToken);

        // Assert
        var failure = (await act.Should().ThrowAsync<TelegramExportFormatException>()).Which;
        failure.Problem.Should().Be(TelegramExportFormatProblem.Damaged);
        failure.ConversationName.Should().Be("Pat Partner");
    }

    [Theory]
    [InlineData("<!DOCTYPE html><html><body>Exported Data</body></html>", TelegramExportFormatProblem.NotJson)]
    [InlineData("", TelegramExportFormatProblem.NotJson)]
    [InlineData("[ 1, 2, 3 ]", TelegramExportFormatProblem.NotTelegramExport)]
    [InlineData("\"text\"", TelegramExportFormatProblem.NotTelegramExport)]
    [InlineData("""{ "name": "package", "version": "1.0.0", "dependencies": { "a": "1" } }""", TelegramExportFormatProblem.NotTelegramExport)]
    [InlineData("""{ "name": "Team", "type": "private_group", "id": 5 }""", TelegramExportFormatProblem.NotTelegramExport)]
    public async Task ReadAsync_NotAnExport_SaysWhichKindOfFileItIs(string content, TelegramExportFormatProblem expected)
    {
        // Arrange
        using var stream = TelegramExportJson.Stream(content);

        // Act
        var act = () => new TelegramExportJsonReader(stream).ReadAsync(new RecordingTelegramExportEvents(), TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<TelegramExportFormatException>()).Which.Problem.Should().Be(expected);
    }

    [Fact]
    public async Task ReadAsync_Cancelled_Stops()
    {
        // Arrange
        using var stream = TelegramExportJson.Stream(TwoChats);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act
        var act = () => new TelegramExportJsonReader(new CancellingStream(stream)).ReadAsync(new RecordingTelegramExportEvents(), cancellation.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private sealed class CancellingStream(Stream inner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return inner.ReadAsync(buffer, cancellationToken);
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
