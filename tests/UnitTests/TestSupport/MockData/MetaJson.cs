using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

/// <summary>Chat files in the shape both of Meta's exports write them, every text written byte by byte as Meta writes
/// it; every name, text and id is made up.</summary>
internal static class MetaJson
{
    public const string Owner = "Остап Тестовий";

    public const string SelfFolder = "ostaptestovyi_1111111111111111";
    public const string GroupFolder = "team_2222222222222222";
    public const string GroupChatId = "2222222222222222";

    /// <summary>The id that ends the folder of the partner of each export's tests.</summary>
    public const string PartnerChatId = "1234567890123456";

    public const long FirstTimestampMs = 1_700_000_000_000;

    public static string Thread(string title, IEnumerable<string> participants, IEnumerable<string> newestFirst, string extra = "") => $$"""
        {
          "participants": [ {{string.Join(", ", participants.Select(name => $$"""{ "name": {{Quote(name)}} }"""))}} ],
          "messages": [ {{string.Join(",\n", newestFirst)}} ],
          "title": {{Quote(title)}},
          "is_still_participant": true,
          "thread_path": "inbox/folder",
          "magic_words": []{{(extra.Length == 0 ? string.Empty : ",\n" + extra)}}
        }
        """;

    public static string Private(string partner, params string[] newestFirst) => Thread(partner, [partner, Owner], newestFirst);

    public static string Group(string title, IEnumerable<string> participants, params string[] newestFirst) =>
        Thread(title, participants, newestFirst, """ "joinable_mode": { "mode": 1, "link": "" } """);

    public static string Message(string sender, long timestampMs, string? content = null, string extra = "") => $$"""
        {
          "sender_name": {{Quote(sender)}},
          "timestamp_ms": {{Number(timestampMs)}}{{(content is null ? string.Empty : $",\n  \"content\": {Quote(content)}")}},
          "is_geoblocked_for_viewer": false,
          "is_unsent_image_by_messenger_kid_parent": false{{(extra.Length == 0 ? string.Empty : ",\n  " + extra)}}
        }
        """;

    /// <summary>Owner and partner in turn, a second apart, each saying its place; newest first, as Meta lists them.</summary>
    public static string[] Conversation(int count, string partner, long firstTimestampMs = FirstTimestampMs) =>
        [.. Enumerable.Range(0, count)
            .Select(index => Message(index % 2 == 0 ? Owner : partner, firstTimestampMs + (index * 1000L), $"message {Number(index)}"))
            .Reverse()];

    /// <summary>As Meta writes a string: every byte of its UTF-8 above ASCII as a <c>\u00XX</c> escape of its own.</summary>
    public static string Quote(string value)
    {
        var quoted = new StringBuilder("\"");
        foreach (var octet in Encoding.UTF8.GetBytes(value))
        {
            if (octet is (byte)'"' or (byte)'\\')
                quoted.Append('\\').Append((char)octet);
            else if (octet is < 0x20 or >= 0x80)
                quoted.Append(CultureInfo.InvariantCulture, $"\\u{octet:x4}");
            else
                quoted.Append((char)octet);
        }

        return quoted.Append('"').ToString();
    }

    public static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>An export archive put together entry by entry, in the order Meta writes it.</summary>
/// <param name="messagesRoot">Where the export keeps its folders of chats.</param>
internal abstract class MetaArchive<TArchive>(string messagesRoot)
    where TArchive : MetaArchive<TArchive>
{
    private readonly List<(string Name, string Content)> _entries = [];

    public TArchive Chat(string folder, string json, int part = 1, string box = "inbox") =>
        Entry($"{messagesRoot}/{box}/{folder}/message_{MetaJson.Number(part)}.json", json);

    public TArchive Photo(string folder, string box = "inbox") =>
        Entry($"{messagesRoot}/{box}/{folder}/photos/{MetaJson.Number(_entries.Count)}.jpg", new string('p', 3000));

    public TArchive Entry(string name, string content)
    {
        _entries.Add((name, content));
        return (TArchive)this;
    }

    public byte[] Build(CompressionLevel level = CompressionLevel.NoCompression) => ZipArchives.Build(level, [.. _entries]);

    /// <summary>As a tool that packs the export anew into a stream writes it: each entry's sizes after its data.</summary>
    public byte[] BuildUnseekable(CompressionLevel level) => ZipArchives.BuildUnseekable(level, [.. _entries]);
}
