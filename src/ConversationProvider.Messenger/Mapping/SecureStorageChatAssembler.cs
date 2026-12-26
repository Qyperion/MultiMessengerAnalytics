using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Messenger.Reading;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Collections.Frozen;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger.Mapping;

/// <summary>Tells what kind of chat a file of secure storage holds and who is who in it, and turns its messages into the
/// provider's. Nothing in the file is an id, so a chat takes the id of its partner's name, or of its group's, and the
/// same name again in the archive takes its place among them as well.</summary>
internal sealed class SecureStorageChatAssembler(MessengerDiagnostics diagnostics)
{
    private const string PlaceholderType = "placeholder";

    // Downloads since 2026 list the calls too, in types no archive has shown yet.
    private const string CallTypePart = "call";

    // What Meta writes in place of the place of a file it did not put in the download.
    private const string FailedDownload = "Failed to download media";

    // A shared location is a link of Messenger's own, its coordinates the only thing in it.
    private const string LocationShare = "messenger://location_share?";

    private static readonly FrozenSet<string> KnownTypes = new[] { "text", "link", "media", PlaceholderType }.ToFrozenSet(StringComparer.Ordinal);

    // Messenger sends a photo on as JPEG whatever it was sent as; what the other extensions are the owner of an archive
    // confirmed.
    private static readonly FrozenDictionary<string, DtoMediaType> MediaTypesByExtension = new Dictionary<string, DtoMediaType>(StringComparer.OrdinalIgnoreCase)
    {
        ["webp"] = DtoMediaType.Sticker,
        ["gif"] = DtoMediaType.Gif,
        ["ogg"] = DtoMediaType.VoiceMsg,
        ["wav"] = DtoMediaType.VoiceMsg,
        ["mp3"] = DtoMediaType.VoiceMsg,
        ["m4a"] = DtoMediaType.VoiceMsg,
        ["aac"] = DtoMediaType.VoiceMsg,
        ["opus"] = DtoMediaType.VoiceMsg,
        ["mp4"] = DtoMediaType.Video,
        ["mov"] = DtoMediaType.Video,
        ["webm"] = DtoMediaType.Video,
        ["jpeg"] = DtoMediaType.Photo,
        ["jpg"] = DtoMediaType.Photo,
        ["png"] = DtoMediaType.Photo,
        ["heic"] = DtoMediaType.Photo,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlySet<string> NoOwnLines = FrozenSet<string>.Empty;

    private readonly Dictionary<(ExportChatShape Shape, string Name), int> _chatsByName = [];

    /// <returns><see langword="null"/> for a chat passed over; the reason is counted.</returns>
    /// <remarks>A chat with one person is joined with its part in the regular export by the partner's name, a group by its
    /// name; the chat with oneself is the owner's in both parts.</remarks>
    public MetaChatRoles? Identify(SecureStorageThread thread)
    {
        List<string> names = [.. thread.Participants.Distinct(StringComparer.Ordinal)];
        var title = TitleOf(thread.ThreadName);
        switch (names.Count)
        {
            case 0:
                diagnostics.SkippedUnknownChats++;
                return null;

            case 1:
                return new MetaChatRoles(ExportChatShape.WithSelf, MetaPeople.IdOf(names[0]), names[0], PartnerName: null, names[0], names[0]);

            case 2:
                // The chat is named after the partner; when it names neither of the two, nothing tells who the partner is.
                if (names.FirstOrDefault(name => string.Equals(name, title, StringComparison.Ordinal)) is not { } partner)
                {
                    diagnostics.SkippedUnclearChats++;
                    return null;
                }

                var owner = names.First(name => !string.Equals(name, partner, StringComparison.Ordinal));
                return new MetaChatRoles(ExportChatShape.WithOnePerson, IdOf(ExportChatShape.WithOnePerson, partner), partner, partner, owner, partner);

            case > ProviderLimits.MaxGroupMembers:
                diagnostics.SkippedLargeGroups++;
                return null;

            default:
                return new MetaChatRoles(ExportChatShape.Group, IdOf(ExportChatShape.Group, title), title, PartnerName: null, OwnerName: null, title);
        }
    }

    /// <returns><see langword="null"/> for a chat with no message to keep, which is counted.</returns>
    public MetaChat? Assemble(SecureStorageThread thread, MetaChatRoles roles)
    {
        var kept = new List<ChatMessage<SecureStorageMessage>>(thread.Messages.Count);
        foreach (var message in thread.Messages)
        {
            if (message is { SenderName: { Length: > 0 } senderName, TimestampMs: { } timestampMs } && !Drops(message))
                kept.Add(new ChatMessage<SecureStorageMessage>(senderName, timestampMs, message));
        }

        if (kept.All(message => message.Payload.IsUnsent))
        {
            diagnostics.EmptyChats++;
            return null;
        }

        // The file lists its messages oldest first.
        kept = MetaTimeOrder.OldestFirst(kept, message => message.TimestampMs);

        var people = new MetaChatPeople(thread.Participants, roles, NoOwnLines);
        return MessengerChat.Assemble(roles, people, kept, (message, fromId, messageId) => Map(message, fromId, messageId, people.IdOf));
    }

    // A message taken back for everyone keeps its time and a line of Meta's in English for its text, and stays to become
    // the trace of who took it back; another line of Meta's, a call's too, is no one's message, and is counted.
    private bool Drops(SecureStorageMessage message)
    {
        if (message.IsUnsent)
            return false;

        if (string.Equals(message.Type, PlaceholderType, StringComparison.Ordinal))
        {
            diagnostics.ServiceLines++;
            return true;
        }

        if (message.Type is { } type && type.Contains(CallTypePart, StringComparison.OrdinalIgnoreCase))
        {
            diagnostics.UnknownMessageTypes.Add(type);
            diagnostics.ServiceLines++;
            return true;
        }

        return false;
    }

    // What a message holds is read from it whatever its type says: a link is a text whose links the analysis reads, and
    // the files sent tell the kind of media by the first one's extension. A file Meta did not put in the download is an
    // attachment it left out.
    private DtoMessage Map(ChatMessage<SecureStorageMessage> message, string fromId, string messageId, Func<string, string> idOfName)
    {
        var raw = message.Payload;
        if (raw.IsUnsent)
        {
            diagnostics.UnsentMessages++;
            return ExportMessages.Unsent(messageId, MetaMessages.DateOf(message.TimestampMs), fromId);
        }

        if (raw.Type is { } type && !KnownTypes.Contains(type))
            diagnostics.UnknownMessageTypes.Add(type);

        var text = raw.Text is { Length: > 0 } content ? content : null;
        var media = raw.MediaUris is [var file, ..] && !string.Equals(file, FailedDownload, StringComparison.Ordinal) ? MediaOf(file) : new DtoMedia();
        if (text?.StartsWith(LocationShare, StringComparison.Ordinal) == true)
        {
            media = new DtoMedia { Type = DtoMediaType.Geo };
            text = null;
        }

        if (media.Type == DtoMediaType.None && (text is null || raw.MediaUris.Count > 0))
            media = new DtoMedia { Type = DtoMediaType.Other };

        return MetaMessages.Message(messageId, fromId, message.TimestampMs, text, media, new DtoCall(), MetaMessages.ReactionsOf(raw.Reactions, idOfName));
    }

    private string IdOf(ExportChatShape shape, string name)
    {
        var place = _chatsByName.GetValueOrDefault((shape, name)) + 1;
        _chatsByName[(shape, name)] = place;
        return ExportIds.OfNamesake(name, place);
    }

    private static string TitleOf(string threadName)
    {
        var end = threadName.LastIndexOf('_');
        return end > 0 && end < threadName.Length - 1 && !threadName.AsSpan(end + 1).ContainsAnyExceptInRange('0', '9')
            ? threadName[..end]
            : threadName;
    }

    // A file of no kind of media keeps its name, whose extension is all the analysis reads of it.
    private static DtoMedia MediaOf(string uri)
    {
        var name = MessengerChat.FileNameOf(uri);
        var dot = name.LastIndexOf('.');
        return dot >= 0 && MediaTypesByExtension.TryGetValue(name[(dot + 1)..], out var type)
            ? new DtoMedia { Type = type }
            : new DtoMedia { Type = DtoMediaType.File, FileName = name };
    }
}
