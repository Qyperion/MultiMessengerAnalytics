using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>A file's chats copied into an import of their own with their messages changed on the way: the owner made
/// another session's or put in place of the stand-in, the times read in another zone. A changed chat's pages are written
/// anew and its stamp made of them as an import makes it, so a chat that comes out as a new file would have made it keeps
/// the same stamp.</summary>
internal static class ExportChatRewrite
{
    private const int PageSize = ExportCorpusKeys.MessagesPerPage;

    /// <summary>Writes the chats of <paramref name="file"/> into the import of <paramref name="token"/>: a chat that
    /// <paramref name="changeOf"/> changes is written anew, any other copied as it is, or, when
    /// <paramref name="leavesUnchangedInPlace"/>, left in the rows it is read from. Whatever stops it takes the import's
    /// rows with it.</summary>
    /// <param name="target">The store the import is written into: <paramref name="source"/>, or the earlier session's at
    /// the join of a repeat sign-in.</param>
    /// <returns>The file as the import holds it, its summary as it was and no group authors.</returns>
    public static async Task<StagedExport> RewriteAsync(
        ExportCorpusStore source, ExportCorpusStore target, string token, ExportCorpusPart file, Func<ExportCorpusChat, ExportChatChange> changeOf,
        bool leavesUnchangedInPlace, CancellationToken cancellationToken)
    {
        var writer = target.OpenWriter(token);
        try
        {
            var entries = new List<ExportCorpusEntry>(file.Chats.Count);
            foreach (var entry in ExportCorpusEntry.Every(file.Chats, file.Conversations))
            {
                if (changeOf(entry.Chat) is { ChangesNothing: false } change)
                {
                    entries.Add(await CopyAsync(source, entry, writer, change, cancellationToken).ConfigureAwait(false));
                }
                else if (leavesUnchangedInPlace)
                {
                    entries.Add(entry);
                }
                else
                {
                    await source.CopyChatRowsAsync([entry], writer, cancellationToken).ConfigureAwait(false);
                    entries.Add(entry with { Chat = entry.Chat with { Token = writer.Token } });
                }
            }

            await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
            return new StagedExport(
                writer.Token, file.Summary, ExportCorpusEntry.ConversationsOf(entries), [.. entries.Select(entry => entry.Chat)], GroupAuthors: []);
        }
        catch
        {
            await target.DeleteImportAsync(writer.Token, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static async Task<ExportCorpusEntry> CopyAsync(
        ExportCorpusStore source, ExportCorpusEntry entry, ExportCorpusWriter writer, ExportChatChange change, CancellationToken cancellationToken)
    {
        var (swap, retiming) = change;
        var chat = entry.Chat;
        var id = chat.Kind == ConversationKind.Private && swap is { } owner ? owner.IdOf(chat.Id) : chat.Id;
        var messages = await ReadMessagesAsync(source, entry, cancellationToken).ConfigureAwait(false);
        var readCount = messages.Count;
        if (swap is not null)
            messages.RemoveAll(message => !swap.ApplyTo(message));

        retiming?.Change(messages, retiming.ReadIn, retiming.Zone);

        var digests = new List<byte[]>((messages.Count + PageSize - 1) / PageSize);
        for (var start = 0; start < messages.Count; start += PageSize)
        {
            var page = messages.GetRange(start, Math.Min(PageSize, messages.Count - start));
            digests.Add(await writer.WritePageAsync(chat.Kind, id, digests.Count, page, cancellationToken).ConfigureAwait(false));
        }

        var membersLeftOut = 0;
        if (chat.Kind == ConversationKind.Group)
        {
            var roster = await source.ReadRosterAsync(chat.Key, cancellationToken).ConfigureAwait(false);
            var rewritten = swap?.ApplyTo(roster) ?? roster;
            membersLeftOut = roster.Users.Count - rewritten.Users.Count;
            await writer.WriteRosterAsync(id, rewritten, cancellationToken).ConfigureAwait(false);
        }

        var stamp = ExportContentStamp.Of(digests, entry.Source.Data);
        var isReshaped = retiming is not null || messages.Count != readCount;
        var written = WithContent(
            swap?.ApplyTo(entry.Source) ?? entry.Source, stamp, isReshaped ? messages : null, messages.Count != readCount, membersLeftOut,
            (messages.Count(ExportCorpusChat.IsServiceMessage), messages.Count(ExportCorpusChat.IsMemberEvent)));
        return new ExportCorpusEntry(
            chat with { Id = id, Token = writer.Token, ContentStamp = stamp, TimeZone = retiming?.Zone.Id ?? chat.TimeZone },
            written);
    }

    /// <param name="reshaped">The chat's messages when their times changed or some were left out, which its last
    /// message then follows.</param>
    /// <param name="isCountChanged">Some messages were left out, so the chat counts the ones kept.</param>
    /// <param name="membersLeftOut">Members the roster lost: a user taken out, or one made a member it already had.</param>
    private static IConversationSource WithContent(
        IConversationSource source, string stamp, List<DtoMessage>? reshaped, bool isCountChanged, int membersLeftOut,
        (int ServiceMessages, int MemberEvents) rows)
    {
        var lastId = reshaped is [.., var last] ? last.MessageId : source.LastMessageId;
        var lastDate = reshaped is { Count: > 0 } ? reshaped.Max(message => message.Date) : source.LastMessageDate;
        var count = isCountChanged ? reshaped?.Count : source.MessagesCount;
        var members = source is DtoChat group ? group.MembersCount - membersLeftOut : (int?)null;
        return source.WithCounts(new ExportRowCounts(count, rows.ServiceMessages, rows.MemberEvents, lastId, lastDate, stamp, members));
    }

    /// <summary>Oldest first, as the pages hold them: every row the chat's count of messages names.</summary>
    /// <exception cref="IOException">A page is not there, or the pages hold another number of rows.</exception>
    private static async Task<List<DtoMessage>> ReadMessagesAsync(ExportCorpusStore source, ExportCorpusEntry entry, CancellationToken cancellationToken)
    {
        var expected = entry.StoredMessages;
        var messages = new List<DtoMessage>(expected);
        for (var pageIndex = 0; pageIndex < ExportCorpusKeys.PagesOf(expected); pageIndex++)
            messages.AddRange(await source.ReadRequiredPageAsync(entry.Chat.Key, pageIndex, cancellationToken).ConfigureAwait(false));

        return messages.Count == expected
            ? messages
            : throw new IOException(string.Create(
                CultureInfo.InvariantCulture, $"The imported chat '{entry.Chat.Id}' holds {messages.Count} of its {expected} messages."));
    }
}

/// <summary>What a rewrite does to one chat's messages.</summary>
/// <param name="Swap">Null to leave whose the messages are.</param>
/// <param name="Retiming">Null to leave their times.</param>
internal readonly record struct ExportChatChange(ExportOwnerSwap? Swap, ExportRetiming? Retiming)
{
    public bool ChangesNothing => Swap is null && Retiming is null;
}
