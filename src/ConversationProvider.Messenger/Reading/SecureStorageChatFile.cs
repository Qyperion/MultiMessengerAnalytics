using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;

using System.Collections.Frozen;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger.Reading;

/// <param name="ThreadName">The partner's name, or the group's, then <c>_</c> and the chat's number among all the chats of
/// the download, which a chat need not keep from one download to the next.</param>
/// <param name="Participants">By display name; a chat with oneself lists the owner twice.</param>
internal sealed record SecureStorageThread(string ThreadName, IReadOnlyList<string> Participants, IReadOnlyList<SecureStorageMessage> Messages);

/// <param name="MediaUris">The files sent, by their place in the archive.</param>
internal sealed record SecureStorageMessage(
    string? SenderName, long? TimestampMs, string? Type, string? Text, IReadOnlyList<string> MediaUris, IReadOnlyList<RawReaction> Reactions, bool IsUnsent);

/// <summary>A chat of the download of secure storage: one JSON file at the archive's root or in its folder of chats, its
/// texts plain UTF-8, no id of the chat, of its people or of its messages.</summary>
internal static class SecureStorageChatFile
{
    private const string MessageKeyPrefix = "messages[].";

    private static readonly FrozenSet<string> ThreadKeys = new[] { "participants", "threadName", "messages" }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> MessageKeys = new[]
    {
        "senderName", "timestamp", "type", "text", "media", "reactions", "isUnsent",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <returns><see langword="null"/> for a JSON file that is no chat: its root names no thread.</returns>
    /// <exception cref="JsonException">The file is not JSON.</exception>
    public static async Task<SecureStorageThread?> ReadAsync(Stream content, ISet<string> unknownKeys, CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        if (root.StringOf("threadName") is not { } threadName)
            return null;

        root.NoteUnknownKeys(ThreadKeys, string.Empty, unknownKeys);

        List<string> participants = [.. root.ItemsOf("participants").Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString() ?? string.Empty)];
        List<SecureStorageMessage> messages =
        [
            .. root.ItemsOf("messages")
                .Where(message => message.ValueKind == JsonValueKind.Object)
                .Select(message => ReadMessage(message, unknownKeys)),
        ];

        return new SecureStorageThread(threadName, participants, messages);
    }

    private static SecureStorageMessage ReadMessage(JsonElement message, ISet<string> unknownKeys)
    {
        message.NoteUnknownKeys(MessageKeys, MessageKeyPrefix, unknownKeys);

        return new SecureStorageMessage(
            message.StringOf("senderName"),
            message.Int64Of("timestamp"),
            message.StringOf("type"),
            message.StringOf("text"),
            [.. message.ItemsOf("media").Select(item => item.StringOf("uri")).OfType<string>()],
            [.. message.ItemsOf("reactions")
                .Select(reaction => (Emoji: reaction.StringOf("reaction"), Actor: reaction.StringOf("actor")))
                .Where(reaction => reaction is { Emoji.Length: > 0, Actor: not null })
                .Select(reaction => new RawReaction(reaction.Emoji!, reaction.Actor!))],
            message.IsTrue("isUnsent"));
    }
}
