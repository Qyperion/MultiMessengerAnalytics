using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp;

/// <summary>
/// Reads a file of WhatsApp's "Export chat" — one chat — into the corpus. The corpus takes a chat's kind and id before
/// its first message, and the file tells them only at its end: a group's line may come last, Web's <c>chat.md</c>
/// with the chat's name may follow the text, and who the owner is takes every author. So the chat's entries are held
/// whole, and its messages go to the corpus once the file is read; the entries are all the memory it takes.
/// </summary>
internal static class WhatsAppExportReader
{
    private const string HalfDayField = "half-day";

    /// <param name="file">The name the file was uploaded under, which may hold the chat's name, the session's zone, which
    /// the file's times are read in, and the account's own user as the session and the files before told it; while
    /// nothing has told it, the user is asked about a group's authors.</param>
    public static async Task<ExportSummary> ReadAsync(
        Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(sink);

        // The times carry no zone, and the server's own would read them wrong without anyone noticing.
        var zone = file.TimeZone
            ?? throw new ArgumentException("A WhatsApp export is read in the session's time zone, and none is given.", nameof(file));

        var sessionOwner = file.KnownOwner;
        var chat = await WhatsAppChatReader.ReadAsync(stream, progress, cancellationToken).ConfigureAwait(false);
        var title = await WhatsAppCopies.SettleAsync(WhatsAppChatName.Of(chat, file.Name), chat, file, zone, cancellationToken).ConfigureAwait(false);
        var cast = WhatsAppChatCast.Of(
            chat, title.Name, WhatsAppAccount.Of(sessionOwner, file.IsKnownOwnerPicked), isOwnerUntold: sessionOwner is null, file.KnownChats);
        var replies = WhatsAppReplies.Of(chat);
        var data = WhatsAppChatData.Of(chat, replies, isGroup: cast.ConversationKind == ConversationKind.Group);
        var entries = EntryTally.Of(chat, cast, replies, data);
        var tally = new ExportReadTally(progress, () => chat.BytesRead);
        if (cast.IsLargeGroup || entries.Messages == 0)
            return tally.Summarize(entries.ToSummary(cast, isKept: false));

        await WriteAsync(chat, title, cast, replies, data, zone, sink, tally, cancellationToken).ConfigureAwait(false);
        return tally.Summarize(entries.ToSummary(cast, isKept: true));
    }

    private static async Task WriteAsync(
        WhatsAppChat chat, WhatsAppChatTitle title, WhatsAppChatCast cast, WhatsAppReplies replies, ProviderData data, TimeZoneInfo zone,
        IExportCorpusSink sink, ExportReadTally tally, CancellationToken cancellationToken)
    {
        tally.Begin(cast.Shape, cast.Title);
        await sink.BeginConversationAsync(cast.ConversationKind, cast.ConversationId, cancellationToken).ConfigureAwait(false);

        var clock = new WhatsAppClock(zone);
        var byParticipant = new Dictionary<string, int>(StringComparer.Ordinal);
        var count = 0;
        DateTime? latest = null;
        string? lastId = null;
        var idsByEntry = new string?[chat.Entries.Count];
        var albums = WhatsAppAlbums.Of(chat);
        for (var at = 0; at < chat.Entries.Count; at++)
        {
            var entry = chat.Entries[at];
            var action = WhatsAppMemberEvents.ActionOf(entry, cast, data);
            var author = action is null && entry.Author is { } name && cast.IsMessage(entry) ? cast.UserOf(name) : null;
            var isUnsent = entry.Kind == WhatsAppEntryKind.Unsent;
            if (action is null && author is null && !isUnsent)
                continue;

            // A quote of a deleted message stays unlinked, as no message of anyone is there to answer.
            var stamp = clock.Stamp(entry.Time);
            if (!isUnsent)
                idsByEntry[at] = stamp.Id.ToString(CultureInfo.InvariantCulture);

            var message = action is not null ? WhatsAppMessages.OfEvent(action, stamp)
                : isUnsent ? WhatsAppMessages.OfUnsent(entry.Author is { } deleter ? cast.UserOfNamed(deleter) : null, stamp)
                : WhatsAppMessages.Of(
                    entry, author?.Id.Id ?? string.Empty, stamp,
                    replyTo: replies.TargetOf(at) is { } target ? idsByEntry[target] : null,
                    album: albums.FirstItemOf(at) is { } first ? idsByEntry[first] : null,
                    told: data);
            await sink.MessageAsync(message, cancellationToken).ConfigureAwait(false);

            // The group's own picker of who the user is counts the members' messages, which an event or a trace is none of.
            if (author is not null)
                byParticipant[author.Id.Id] = byParticipant.GetValueOrDefault(author.Id.Id) + 1;

            lastId = stamp.Id.ToString(CultureInfo.InvariantCulture);
            if (latest is not { } newest || stamp.Utc > newest)
                latest = stamp.Utc;

            count++;
            tally.Message();
        }

        var written = new WrittenChat(count, latest, lastId, byParticipant);
        var conversation = ConversationOf(cast, written, data, zone) with { CopyOfNameId = title.CopyOfNameId };
        await sink.CompleteConversationAsync(conversation, cancellationToken).ConfigureAwait(false);
        tally.NoteLastMessage(latest);
        tally.Report();
    }

    private static ExportConversation ConversationOf(WhatsAppChatCast cast, WrittenChat written, ProviderData data, TimeZoneInfo zone)
    {
        var end = new ExportChatEnd(written.Messages, written.LastMessageId, written.LatestMessageDate);
        var conversation = cast.ConversationKind == ConversationKind.Group
            ? ExportConversation.Group(cast.ConversationId, cast.Title, cast.Participants.Count, cast.Participants, written.MessagesByParticipant, end, data)
            : ExportConversation.Private(cast.ConversationId, cast.Partner, cast.Participants, written.MessagesByParticipant, end, data);
        return conversation with
        {
            ReadInZone = zone,
            IsStretch = true,
            NameId = cast.NameId != cast.ConversationId ? cast.NameId : null,
        };
    }

    /// <param name="LastMessageId">Of the chat's last message, whose id is the largest.</param>
    private sealed record WrittenChat(
        int Messages, DateTime? LatestMessageDate, string? LastMessageId, IReadOnlyDictionary<string, int> MessagesByParticipant);

    /// <summary>What the file held besides its messages, counted before anything is written: of a file with nothing to
    /// analyze nothing is.</summary>
    /// <param name="UnreadCalls">Of <paramref name="ServiceLines"/>, the calls the chat does not tell.</param>
    /// <param name="AreMemberEventsUnread">A group whose events the chat does not tell, so they are lines of the service.</param>
    private sealed record EntryTally(
        WhatsAppChat Chat, WhatsAppReplies Replies, int Messages, int ServiceLines, int UnreadCalls, int UnsentMessages,
        int AdminDeletedMessages, bool AreMemberEventsUnread)
    {
        public static EntryTally Of(WhatsAppChat chat, WhatsAppChatCast cast, WhatsAppReplies replies, ProviderData data)
        {
            int messages = 0, serviceLines = chat.Diagnostics.PreambleLines, unreadCalls = 0, unsent = 0, adminDeleted = 0;
            foreach (var entry in chat.Entries)
            {
                switch (entry.Kind)
                {
                    case WhatsAppEntryKind.Message:
                    case WhatsAppEntryKind.Call when cast.IsMessage(entry):
                        messages++;
                        break;
                    case WhatsAppEntryKind.Service when WhatsAppMemberEvents.ActionOf(entry, cast, data) is not null:
                        break;
                    case WhatsAppEntryKind.Call:
                        serviceLines++;
                        unreadCalls++;
                        break;
                    case WhatsAppEntryKind.Service:
                        serviceLines++;
                        break;
                    case WhatsAppEntryKind.Unsent:
                        unsent++;
                        break;
                    case WhatsAppEntryKind.DeletedByAdmin:
                        adminDeleted++;
                        break;
                }
            }

            var isGroup = cast is { Shape: ExportChatShape.Group, IsLargeGroup: false };
            return new EntryTally(
                chat, replies, messages, serviceLines, unreadCalls, unsent, adminDeleted,
                AreMemberEventsUnread: isGroup && !data.HasFlag(ProviderData.MemberEvents));
        }

        /// <param name="isKept">False for a chat with nothing to analyze, of which nothing is written.</param>
        public ExportSummary ToSummary(WhatsAppChatCast cast, bool isKept)
        {
            var diagnostics = Chat.Diagnostics;
            return new ExportSummary
            {
                Owner = cast.AccountOwner,
                IsOwnerDerived = !cast.IsOwnerNamed,
                IsSingleChat = true,
                AuthorsGoByProfileNames = Chat.Source != WhatsAppSource.Web,
                SkippedLargeGroups = cast.IsLargeGroup ? 1 : 0,
                EmptyChats = !cast.IsLargeGroup && Messages == 0 ? 1 : 0,
                ServiceLines = ServiceLines,
                UnreadCalls = UnreadCalls,
                GroupsWithUnreadMemberEvents = isKept && AreMemberEventsUnread ? 1 : 0,
                UnsentMessages = isKept ? UnsentMessages : 0,
                AdminDeletedMessages = AdminDeletedMessages,
                TruncatedTexts = diagnostics.CutLines,
                TruncatedChats = diagnostics.IsCutShort ? 1 : 0,
                GuessedDateOrderChats = diagnostics.IsDateOrderGuessed ? 1 : 0,
                UnlinkedReplies = Replies.Unlinked,
                UnmatchedReplyChats = Replies.IsUnmatched ? 1 : 0,
                UnknownMarkerMessages = diagnostics.UnknownMarkerMessages,
                UnknownMessageTypes = [.. diagnostics.UnknownMarkers],
                UnknownValues = [.. diagnostics.UnknownHalfDayMarkers.Select(marker => $"{HalfDayField}={marker}")],
            };
        }
    }
}
