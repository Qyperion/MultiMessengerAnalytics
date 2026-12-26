using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>A message of a chat file of Meta's exports, as Instagram and Messenger both write it.</summary>
/// <param name="Content">Null for none.</param>
internal sealed record MetaMessage(string Sender, DateTime AtUtc, string? Content)
{
    /// <summary>The keys of what was sent besides the text: <c>photos</c>, <c>videos</c>, <c>audio_files</c>,
    /// <c>gifs</c>, <c>files</c>, each with the files' places in the archive.</summary>
    public IReadOnlyList<(string Key, string Uri)> Files { get; init; } = [];

    public string? StickerUri { get; init; }

    public (string Link, string? Text, string? Owner)? Share { get; init; }

    public IReadOnlyList<(string Emoji, string Actor)> Reactions { get; init; } = [];

    public long? CallSeconds { get; init; }
}

/// <summary>A chat's <c>message_1.json</c> of Meta's exports: the participants and the messages newest first, every text
/// written byte by byte as Meta writes it (each byte of its UTF-8 a character of its own).</summary>
internal static class MetaThreadJson
{
    private static readonly JsonWriterOptions Options = new() { Indented = true, Encoder = JavaScriptEncoder.Default };

    public static byte[] Write(string title, IEnumerable<string> participants, bool isGroup, string threadPath, IEnumerable<MetaMessage> oldestFirst)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, Options))
        {
            json.WriteStartObject();
            json.WriteStartArray("participants");
            foreach (var name in participants)
            {
                json.WriteStartObject();
                json.WriteString("name", Mangled(name));
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("messages");
            foreach (var message in oldestFirst.Reverse())
                WriteMessage(json, message);

            json.WriteEndArray();
            json.WriteString("title", Mangled(title));
            json.WriteBoolean("is_still_participant", true);
            json.WriteString("thread_path", threadPath);
            json.WriteStartArray("magic_words");
            json.WriteEndArray();
            if (isGroup)
            {
                json.WriteStartObject("joinable_mode");
                json.WriteNumber("mode", 1);
                json.WriteString("link", string.Empty);
                json.WriteEndObject();
            }

            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    /// <summary>The name of a chat's folder: the title's letters and digits, then the chat's id.</summary>
    public static string FolderOf(string title, long id)
    {
        var letters = new string([.. title.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]);
        return $"{(letters.Length == 0 ? "chat" : letters)}_{id.ToString(CultureInfo.InvariantCulture)}";
    }

    public static long MillisecondsOf(DateTime utc) => new DateTimeOffset(utc).ToUnixTimeMilliseconds();

    /// <summary>"A, B and C", as Meta lists people in a line of its own.</summary>
    public static string Listed(IReadOnlyList<string> names) =>
        names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";

    private static void WriteMessage(Utf8JsonWriter json, MetaMessage message)
    {
        json.WriteStartObject();
        json.WriteString("sender_name", Mangled(message.Sender));
        json.WriteNumber("timestamp_ms", MillisecondsOf(message.AtUtc));
        if (message.Content is { } content)
            json.WriteString("content", Mangled(content));

        foreach (var files in message.Files.GroupBy(file => file.Key))
        {
            json.WriteStartArray(files.Key);
            foreach (var (_, uri) in files)
            {
                json.WriteStartObject();
                json.WriteString("uri", uri);
                json.WriteNumber("creation_timestamp", new DateTimeOffset(message.AtUtc).ToUnixTimeSeconds());
                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        if (message.StickerUri is { } sticker)
        {
            json.WriteStartObject("sticker");
            json.WriteString("uri", sticker);
            json.WriteEndObject();
        }

        if (message.Share is var (link, text, owner))
        {
            json.WriteStartObject("share");
            json.WriteString("link", link);
            if (text is not null)
                json.WriteString("share_text", Mangled(text));
            if (owner is not null)
                json.WriteString("original_content_owner", Mangled(owner));
            json.WriteEndObject();
        }

        if (message.Reactions.Count > 0)
        {
            json.WriteStartArray("reactions");
            foreach (var (emoji, actor) in message.Reactions)
            {
                json.WriteStartObject();
                json.WriteString("reaction", Mangled(emoji));
                json.WriteString("actor", Mangled(actor));
                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        if (message.CallSeconds is { } seconds)
            json.WriteNumber("call_duration", seconds);

        json.WriteBoolean("is_geoblocked_for_viewer", false);
        json.WriteBoolean("is_unsent_image_by_messenger_kid_parent", false);
        json.WriteEndObject();
    }

    // Each byte of the UTF-8 as the character of the same number, which the encoder then writes as "\u00XX".
    private static string Mangled(string text) => Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(text));
}
