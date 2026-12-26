using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram.Mapping;

/// <summary>Fills each field the way the other providers do for the same situation, so one analysis reads all sources
/// alike. Meta writes its own lines among the texts, in English whatever the account's language, except the line about
/// an attachment.</summary>
internal sealed partial class InstagramMessageMapper(MetaDiagnostics diagnostics, AttachmentPlaceholders placeholders)
{
    private const string LikeNotice = "Liked a message";

    /// <summary>A notice of a reaction repeats a reaction the message it answers already carries, and a call's start or
    /// a line of what was done in the chat is the service's, not anyone's message: none becomes a message, and only
    /// the service's lines are counted. A message taken back for everyone stays, to become the trace of who took it
    /// back.</summary>
    public bool Drops(ThreadMessage threadMessage, InstagramCalls calls, bool isGroup)
    {
        if (calls.IsStartOfACall(threadMessage))
        {
            diagnostics.ServiceLines++;
            return true;
        }

        var message = threadMessage.Raw;
        if (message.IsUnsent)
            return false;

        if (message.Content is not { } content || message.HasAttachment)
            return false;

        if (string.Equals(content, LikeNotice, StringComparison.Ordinal) || ReactionNotice().IsMatch(content))
            return true;

        // A group's line of who came or went stays, to become the group's event.
        if (isGroup && InstagramMemberEvents.LineOf(content) is not null)
            return false;

        if (InstagramServiceLines.IsServiceLine(content, isGroup))
        {
            diagnostics.ServiceLines++;
            return true;
        }

        return false;
    }

    /// <param name="idOfName">Who a name is within the chat.</param>
    public DtoMessage Map(ThreadMessage message, string fromId, string messageId, Func<string, string> idOfName, InstagramCalls calls)
    {
        var raw = message.Raw;
        var text = raw.Content is { Length: > 0 } content ? content : null;

        var call = new DtoCall();
        if (calls.CallOf(message) is { } messageCall)
        {
            call = messageCall;
            text = null;
        }

        var isPlaceholder = text is not null && placeholders.IsPlaceholder(text);
        if (isPlaceholder)
            text = null;

        // Something was sent that the export does not hold: an attachment it left out, or a message with nothing but
        // its author and time.
        var media = MediaOf(raw);
        if (media.Type == DtoMediaType.None && call.Type == DtoCallType.None && (isPlaceholder || raw.Content is null))
            media = new DtoMedia { Type = DtoMediaType.Other };

        var forward = ForwardOf(media, text);
        var mapped = MetaMessages.Message(messageId, fromId, message.TimestampMs, text, media, call, MetaMessages.ReactionsOf(raw.Reactions, idOfName));
        mapped.ForwardInfo = forward;
        return mapped;
    }

    // The words of a forwarded message count as nobody's, so a share the sender wrote something on stays their message;
    // an answer to a story always does.
    private static DtoForwardInfo? ForwardOf(DtoMedia media, string? text) =>
        text is null && media.Type is DtoMediaType.SharedReel or DtoMediaType.SharedPost
            ? new DtoForwardInfo { SourceName = media.ContentOwner ?? string.Empty }
            : null;

    private static DtoMedia MediaOf(RawMessage raw)
    {
        if (MetaMessages.SentMediaOf(raw) is { } sent)
            return sent;

        // The share's caption is the shared post's, not the sender's words, so it never becomes the message's text.
        if (raw.Share is { } share)
        {
            return new DtoMedia
            {
                Type = InstagramShares.TypeOf(share),
                Url = share.Link is { Length: > 0 } link ? link : null,
                ContentOwner = share.OriginalContentOwner,
            };
        }

        return new DtoMedia();
    }

    // In a group the notice names who reacted.
    [GeneratedRegex(@"^(?:Reacted|.{1,64} reacted) .+ to your message ?$", RegexOptions.CultureInvariant | RegexOptions.Singleline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ReactionNotice();
}
