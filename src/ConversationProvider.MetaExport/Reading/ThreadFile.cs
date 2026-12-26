using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;

using System.Collections.Frozen;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;

/// <param name="Number">The file's number among the chat's files.</param>
/// <param name="NewestFirst">In the file's order.</param>
internal sealed record ThreadPart(int Number, string Title, IReadOnlyList<string> Participants, bool IsJoinable, IReadOnlyList<RawMessage> NewestFirst);

internal sealed record RawMessage
{
    public string? SenderName { get; init; }
    public long? TimestampMs { get; init; }
    public string? Content { get; init; }
    public RawShare? Share { get; init; }
    public IReadOnlyList<RawReaction> Reactions { get; init; } = [];
    public int Photos { get; init; }
    public int Videos { get; init; }
    public int AudioFiles { get; init; }
    public int Gifs { get; init; }

    /// <summary>Where each file sent lies in the archive; empty for a file whose place the export does not give.</summary>
    public IReadOnlyList<string> Files { get; init; } = [];

    public bool HasSticker { get; init; }
    public long? CallDurationSeconds { get; init; }

    /// <summary>Taken back by its author for everyone: only the author and the time are left.</summary>
    public bool IsUnsent { get; init; }

    /// <summary>Anything sent besides the text: a share, a file or a call.</summary>
    public bool HasAttachment =>
        Share is not null || Photos + Videos + AudioFiles + Gifs + Files.Count > 0 || HasSticker || CallDurationSeconds is not null;
}

/// <param name="OriginalContentOwner">The username of whoever posted what is shared.</param>
/// <param name="ProfileUsername">Set when the share is a profile.</param>
internal sealed record RawShare(string? Link, string? OriginalContentOwner, string? ProfileUsername);

internal sealed record RawReaction(string Emoji, string ActorName);

/// <summary>One <c>message_N.json</c> of a chat, as Instagram and Messenger both write it.</summary>
internal static class ThreadFile
{
    private const string MessageKeyPrefix = "messages[].";

    // A group's "image" is its photo, never read.
    private static readonly FrozenSet<string> ThreadKeys = new[]
    {
        "participants", "messages", "title", "is_still_participant", "thread_path", "magic_words", "joinable_mode", "is_pending", "image",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The keys of a message that both exports write; a reader adds those only its own export has, so a key
    /// of the other export still reports as new.</summary>
    public static FrozenSet<string> SharedMessageKeys { get; } = new[]
    {
        "sender_name", "timestamp_ms", "content", "share", "reactions", "photos", "videos", "audio_files", "gifs", "call_duration",
        "sticker", "is_unsent", "is_geoblocked_for_viewer", "is_unsent_image_by_messenger_kid_parent",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <param name="messageKeys">The keys of a message the reader knows; any other is reported as new.</param>
    /// <exception cref="JsonException">The file is not a chat's JSON.</exception>
    public static async Task<ThreadPart> ReadAsync(
        Stream content, int number, FrozenSet<string> messageKeys, ISet<string> unknownKeys, CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("A chat file holds no object.");

        root.NoteUnknownKeys(ThreadKeys, string.Empty, unknownKeys);

        var participants = root.ItemsOf("participants")
            .Select(participant => TextOf(participant, "name"))
            .OfType<string>()
            .ToList();

        var messages = root.ItemsOf("messages")
            .Where(message => message.ValueKind == JsonValueKind.Object)
            .Select(message => ReadMessage(message, messageKeys, unknownKeys))
            .ToList();

        var isJoinable = root.Of("joinable_mode") is { ValueKind: not JsonValueKind.Null };
        return new ThreadPart(number, TextOf(root, "title") ?? string.Empty, participants, isJoinable, messages);
    }

    private static RawMessage ReadMessage(JsonElement message, FrozenSet<string> messageKeys, ISet<string> unknownKeys)
    {
        message.NoteUnknownKeys(messageKeys, MessageKeyPrefix, unknownKeys);

        return new RawMessage
        {
            SenderName = TextOf(message, "sender_name"),
            TimestampMs = message.Int64Of("timestamp_ms"),
            Content = TextOf(message, "content"),
            Share = message.ObjectOf("share") is { } share
                ? new RawShare(
                    TextOf(share, "link"),
                    TextOf(share, "original_content_owner"),
                    TextOf(share, "profile_share_username"))
                : null,
            Reactions = [.. message.ItemsOf("reactions")
                .Select(reaction => (Emoji: TextOf(reaction, "reaction"), Actor: TextOf(reaction, "actor")))
                .Where(reaction => reaction is { Emoji.Length: > 0, Actor: not null })
                .Select(reaction => new RawReaction(reaction.Emoji!, reaction.Actor!))],
            Photos = message.ItemsOf("photos").Count(),
            Videos = message.ItemsOf("videos").Count(),
            AudioFiles = message.ItemsOf("audio_files").Count(),
            Gifs = message.ItemsOf("gifs").Count(),
            Files = [.. message.ItemsOf("files").Select(file => TextOf(file, "uri") ?? string.Empty)],
            HasSticker = message.ObjectOf("sticker") is not null,
            CallDurationSeconds = message.Int64Of("call_duration"),
            IsUnsent = message.IsTrue("is_unsent"),
        };
    }

    private static string? TextOf(JsonElement element, string name) => element.StringOf(name) is { } text ? MetaText.Repair(text) : null;
}
