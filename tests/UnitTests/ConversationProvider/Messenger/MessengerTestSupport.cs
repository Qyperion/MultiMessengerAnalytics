using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.IO.Compression;
using System.Text;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger.MessengerJson;
using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger;

/// <summary>The people of a Messenger export's tests; every name and id is made up.</summary>
internal static class MessengerJson
{
    public const string Partner = "Мирослава Приклад";
    public const string Other = "Pat Partner";

    public const string PartnerFolder = "myroslavapryklad_" + PartnerChatId;
    public const string OtherFolder = "patpartner_3333333333333333";
    public const string OtherChatId = "3333333333333333";
}

/// <summary>An archive of the regular export put together entry by entry, in the order Meta writes it.</summary>
internal sealed class MessengerExportArchive() : MetaArchive<MessengerExportArchive>(MessagesRoot)
{
    public const string MessagesRoot = "your_facebook_activity/messages";

    public Task<ExportSummary> ReadAsync(RecordingCorpusSink sink, IProgress<ExportReadProgress>? progress = null) =>
        MessengerArchives.ReadAsync(Build(), sink, progress);
}

/// <summary>Chat files of secure storage in the shape Meta writes them: plain UTF-8, every key of a message present;
/// every name, text and file is made up.</summary>
internal static class SecureStorageJson
{
    public static string Thread(string threadName, IEnumerable<string> participants, params string[] oldestFirst) => $$"""
        {
          "participants": [ {{string.Join(", ", participants.Select(Quote))}} ],
          "threadName": {{Quote(threadName)}},
          "messages": [ {{string.Join(",\n", oldestFirst)}} ]
        }
        """;

    /// <param name="reactions">Pairs of who reacted and with what.</param>
    public static string Message(
        string sender, long timestampMs, string type = "text", string text = "", IEnumerable<string>? media = null,
        IEnumerable<(string Actor, string Reaction)>? reactions = null, bool isUnsent = false, string extra = "") => $$"""
        {
          "isUnsent": {{(isUnsent ? "true" : "false")}},
          "media": [ {{string.Join(", ", (media ?? []).Select(uri => $$"""{ "uri": {{Quote(uri)}} }"""))}} ],
          "reactions": [ {{string.Join(", ", (reactions ?? []).Select(reaction => $$"""{ "actor": {{Quote(reaction.Actor)}}, "reaction": {{Quote(reaction.Reaction)}} }"""))}} ],
          "senderName": {{Quote(sender)}},
          "text": {{Quote(text)}},
          "timestamp": {{Number(timestampMs)}},
          "type": {{Quote(type)}}{{(extra.Length == 0 ? string.Empty : ",\n  " + extra)}}
        }
        """;

    /// <summary>As secure storage writes a string: as it is, only a quote, a backslash and control characters escaped.</summary>
    public static string Quote(string value)
    {
        var quoted = new StringBuilder("\"");
        foreach (var character in value)
        {
            if (character is '"' or '\\')
                quoted.Append('\\').Append(character);
            else if (character < ' ')
                quoted.Append(CultureInfo.InvariantCulture, $"\\u{(int)character:x4}");
            else
                quoted.Append(character);
        }

        return quoted.Append('"').ToString();
    }
}

/// <summary>A download of secure storage put together entry by entry: the chats' files at the root, then the files sent,
/// each entry's sizes after its data as the archive is written into a stream.</summary>
internal sealed class SecureStorageArchive
{
    private readonly List<(string Name, string Content)> _entries = [];

    public SecureStorageArchive Chat(string threadName, string json) => Entry($"{threadName}.json", json);

    public SecureStorageArchive Media(string fileName) => Entry($"media/{fileName}", new string('m', 3000));

    public SecureStorageArchive Entry(string name, string content)
    {
        _entries.Add((name, content));
        return this;
    }

    public byte[] Build() => ZipArchives.BuildUnseekable(CompressionLevel.Optimal, [.. _entries]);

    public Task<ExportSummary> ReadAsync(RecordingCorpusSink sink, IProgress<ExportReadProgress>? progress = null) =>
        MessengerArchives.ReadAsync(Build(), sink, progress: progress);
}

internal static class MessengerArchives
{
    private const string Cutover = "e2ee_cutover";

    // One example of each kind the two archives hold, and of what tempts a reader to make up the kinds they do not hold:
    // a call, two photos sent together, a link with its page's caption, a group.
    public static byte[] EveryKindOfExportMessage() => new MessengerExportArchive()
        .Chat(PartnerFolder, Private(Partner,
            Message(Partner, FirstTimestampMs + 9000, extra: """ "call_duration": 65 """),
            Message(Owner, FirstTimestampMs + 8000, extra: """ "photos": [ { "uri": "a.jpg", "creation_timestamp": 1 }, { "uri": "b.jpg", "creation_timestamp": 1 } ] """),
            Message(Partner, FirstTimestampMs + 7000, extra: """ "videos": [ { "uri": "a.mp4", "creation_timestamp": 1 } ] """),
            Message(Owner, FirstTimestampMs + 6000, extra: """ "audio_files": [ { "uri": "a.ogg", "creation_timestamp": 1 } ] """),
            Message(Partner, FirstTimestampMs + 5000, extra: """ "gifs": [ { "uri": "a.gif" } ] """),
            Message(Owner, FirstTimestampMs + 4000, extra: """ "sticker": { "uri": "messages/stickers_used/a.png", "ai_stickers": [] } """),
            Message(Partner, FirstTimestampMs + 3000, extra: """ "files": [ { "uri": "a.pdf", "creation_timestamp": 1 } ] """),
            Message(Owner, FirstTimestampMs + 2000, "https://example.com/a", """ "share": { "link": "https://example.com/a", "share_text": "caption" } """),
            Message(Partner, FirstTimestampMs + 1000, "hello"),
            Message(Owner, FirstTimestampMs)), box: Cutover)
        .Chat(GroupFolder, Group("Team", [Owner, Partner, Other], Message(Other, FirstTimestampMs + 500, "hi all"), Message(Owner, FirstTimestampMs + 400, "hi")), box: Cutover)
        .Build();

    public static byte[] EveryKindOfSecureStorageMessage() => new SecureStorageArchive()
        .Chat($"{Partner}_1", SecureStorageJson.Thread($"{Partner}_1", [Owner, Partner],
            SecureStorageJson.Message(Partner, FirstTimestampMs + 60_000, text: "later", reactions: [(Owner, "👍")]),
            SecureStorageJson.Message(Owner, FirstTimestampMs + 61_000, "media", media: ["./media/a.jpeg", "./media/b.jpeg"]),
            SecureStorageJson.Message(Partner, FirstTimestampMs + 62_000, "media", media: ["./media/c.mp4"]),
            SecureStorageJson.Message(Owner, FirstTimestampMs + 63_000, "media", media: ["./media/d.ogg"]),
            SecureStorageJson.Message(Partner, FirstTimestampMs + 64_000, "media", media: ["./media/e.gif"]),
            SecureStorageJson.Message(Owner, FirstTimestampMs + 65_000, "media", media: ["./media/f.webp"]),
            SecureStorageJson.Message(Partner, FirstTimestampMs + 66_000, "media", media: ["./media/g.pdf"]),
            SecureStorageJson.Message(Owner, FirstTimestampMs + 67_000, "link", "messenger://location_share?lat=1&long=2")))
        .Chat("Team_2", SecureStorageJson.Thread("Team_2", [Owner, Partner, Other],
            SecureStorageJson.Message(Other, FirstTimestampMs + 70_000, text: "hi all")))
        .Build();

    public static Task<ExportSummary> ReadAsync(
        byte[] archive, RecordingCorpusSink sink, IProgress<ExportReadProgress>? progress = null) =>
        MessengerArchiveReader.ReadAsync(ZipArchives.Upload(archive), sink, progress, TestContext.Current.CancellationToken);
}
