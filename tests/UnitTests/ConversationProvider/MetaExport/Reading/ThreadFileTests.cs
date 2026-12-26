using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;

using System.Collections.Frozen;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.MetaExport.Reading;

public class ThreadFileTests
{
    private static string Chat(params string[] messages) => $$"""
        {
          "participants": [ { "name": "Pat Partner" }, { "name": "Sam Sample" } ],
          "messages": [ {{string.Join(",\n", messages)}} ],
          "title": "Pat Partner",
          "is_still_participant": true,
          "thread_path": "inbox/patpartner_1234567890123456",
          "magic_words": []
        }
        """;

    private static async Task<(ThreadPart Part, SortedSet<string> UnknownKeys)> ReadAsync(string json, FrozenSet<string>? messageKeys = null)
    {
        var unknownKeys = new SortedSet<string>(StringComparer.Ordinal);
        using var content = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var part = await ThreadFile.ReadAsync(
            content, number: 1, messageKeys ?? MessengerArchiveReader.ExportMessageKeys, unknownKeys, TestContext.Current.CancellationToken);
        return (part, unknownKeys);
    }

    [Fact]
    public async Task ReadAsync_StickerFilesAndAMessageTakenBack_ReadsEachAsWhatWasSent()
    {
        // Arrange
        var json = Chat(
            """{ "sender_name": "Pat Partner", "timestamp_ms": 1700000003000, "is_unsent": true }""",
            """{ "sender_name": "Pat Partner", "timestamp_ms": 1700000002000, "files": [ { "uri": "a.pdf", "creation_timestamp": 1 }, { "uri": "b.docx", "creation_timestamp": 2 } ] }""",
            """{ "sender_name": "Sam Sample", "timestamp_ms": 1700000001000, "sticker": { "uri": "messages/stickers_used/1.png", "ai_stickers": [] } }""",
            """{ "sender_name": "Sam Sample", "timestamp_ms": 1700000000000, "content": "hello" }""");

        // Act
        var (part, unknownKeys) = await ReadAsync(json);

        // Assert
        part.NewestFirst.Select(message => (message.IsUnsent, Files: string.Join(' ', message.Files), message.HasSticker, message.HasAttachment)).Should().Equal(
            (true, "", false, false),
            (false, "a.pdf b.docx", false, true),
            (false, "", true, true),
            (false, "", false, false));
        unknownKeys.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_SendersAddress_IsNotReportedAsANewKey()
    {
        // Arrange
        var json = Chat("""{ "sender_name": "Pat Partner", "timestamp_ms": 1700000000000, "content": "hello", "ip": "203.0.113.7" }""");

        // Act
        var (part, unknownKeys) = await ReadAsync(json);

        // Assert
        unknownKeys.Should().BeEmpty();
        part.NewestFirst.Should().ContainSingle().Which.Content.Should().Be("hello");
    }

    [Fact]
    public async Task ReadAsync_KeysOnlyMessengerWrites_AreNewToAReaderOfTheSharedKeys()
    {
        // Arrange
        var json = Chat(
            """{ "sender_name": "Pat Partner", "timestamp_ms": 1700000002000, "is_unsent": true, "ip": "203.0.113.7" }""",
            """{ "sender_name": "Pat Partner", "timestamp_ms": 1700000001000, "files": [ { "uri": "a.pdf" } ] }""",
            """{ "sender_name": "Sam Sample", "timestamp_ms": 1700000000000, "sticker": { "uri": "1.png" }, "ai_stickers": [] }""");

        // Act
        var (_, unknownKeys) = await ReadAsync(json, ThreadFile.SharedMessageKeys);

        // Assert
        unknownKeys.Should().Equal("messages[].ai_stickers", "messages[].files", "messages[].ip");
    }

    [Fact]
    public async Task ReadAsync_KeysItDoesNotKnow_ReportsThemByWhereTheyStand()
    {
        // Arrange
        var json = Chat("""{ "sender_name": "Pat Partner", "timestamp_ms": 1700000000000, "poll": {} }""")
            .Replace("\"magic_words\": []", "\"magic_words\": [], \"theme\": \"blue\"", StringComparison.Ordinal);

        // Act
        var (_, unknownKeys) = await ReadAsync(json, ThreadFile.SharedMessageKeys);

        // Assert
        unknownKeys.Should().Equal("messages[].poll", "theme");
    }
}
