using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger.Mapping;

/// <summary>Turns a message of the regular export into the provider's. Meta's own lines among the texts are left out or
/// stand for what the export does not hold; a shared link's caption is the linked page's, never the sender's words.</summary>
internal sealed class AccountExportMessageMapper(MessengerDiagnostics diagnostics, MessengerServiceLines lines)
{
    /// <summary>A line of the service is no one's message; it is counted. A group's own lines are told only in a group,
    /// where a person's words of their shape are least likely; a line of a nickname, the theme or the quick reaction in
    /// any chat, as Messenger lets those be set with one person too. A message taken back for everyone stays, to become
    /// the trace of who took it back.</summary>
    /// <param name="names">The chat's people by their whole names and by the first words of them.</param>
    public bool Drops(RawMessage message, IReadOnlySet<string> names, bool isGroup)
    {
        if (message.IsUnsent)
            return false;

        var author = message.SenderName ?? string.Empty;
        if (message.Content is { } content
            && !message.HasAttachment
            && (MessengerServiceLines.IsServiceLine(content, names) || MessengerServiceLines.IsAnyChatLine(content, author) || (isGroup && MessengerServiceLines.IsGroupLine(content, author))))
        {
            diagnostics.ServiceLines++;
            return true;
        }

        return false;
    }

    /// <param name="idOfName">Who a name is within the chat.</param>
    public DtoMessage Map(ChatMessage<RawMessage> message, string fromId, string messageId, Func<string, string> idOfName, bool isGroup)
    {
        var raw = message.Payload;
        if (raw.IsUnsent)
        {
            diagnostics.UnsentMessages++;
            return ExportMessages.Unsent(messageId, MetaMessages.DateOf(message.TimestampMs), fromId);
        }

        var text = raw.Content is { Length: > 0 } content ? content : null;

        // Meta's line about the call, in the interface's language, is no one's words.
        var call = new DtoCall();
        if (raw.CallDurationSeconds is { } duration)
        {
            call = isGroup ? GroupCallOf(duration) : CallOf(duration);
            text = null;
        }

        if (text is not null && lines.IsPlaceholder(text, message.SenderName))
            text = null;

        // Something was sent that the export does not hold: an attachment it left out, or a message with nothing but
        // its author and time.
        var media = MediaOf(raw);
        if (media.Type == DtoMediaType.None && call.Type == DtoCallType.None && text is null)
            media = new DtoMedia { Type = DtoMediaType.Other };

        return MetaMessages.Message(messageId, fromId, message.TimestampMs, text, media, call, MetaMessages.ReactionsOf(raw.Reactions, idOfName));
    }

    private static DtoMedia MediaOf(RawMessage raw)
    {
        if (MetaMessages.SentMediaOf(raw) is { } sent)
            return sent;

        if (raw.Files is [var file, ..])
            return new DtoMedia { Type = DtoMediaType.File, FileName = file.Length > 0 ? MessengerChat.FileNameOf(file) : null };

        if (raw.Share is { } share)
            return new DtoMedia { Type = DtoMediaType.WebLink, Url = share.Link is { Length: > 0 } link ? link : null };

        return new DtoMedia();
    }

    // The export does not say whether a call had video; a call that lasted nothing was not answered.
    private static DtoCall CallOf(long durationSeconds) => new()
    {
        Type = DtoCallType.AudioCall,
        Duration = (int)Math.Clamp(durationSeconds, 0, int.MaxValue),
        DiscardReason = durationSeconds == 0 ? DtoCallDiscardReason.Missed : DtoCallDiscardReason.Hangup,
    };

    // A group's call comes as the line of whoever started it, at no length, and the lines of those who joined it: its
    // length is not told, and no one missed it.
    private static DtoCall GroupCallOf(long durationSeconds) => new()
    {
        Type = DtoCallType.GroupCall,
        Duration = (int)Math.Clamp(durationSeconds, 0, int.MaxValue),
    };
}
