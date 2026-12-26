using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// Whether a file named "Team (2)" is a second file of the group "Team" known already, or of a group whose own name ends
/// so. The two are one group when they share a message; when their times do not meet, as those of two stretches of a long
/// group may not, when they share a member besides the owner, who is in every group of theirs.
/// </summary>
internal static class WhatsAppCopies
{
    /// <returns><paramref name="title"/> without the number, or as it is while no known chat proves to be the same.</returns>
    public static async Task<WhatsAppChatTitle> SettleAsync(
        WhatsAppChatTitle title, WhatsAppChat chat, ExportFile file, TimeZoneInfo zone, CancellationToken cancellationToken)
    {
        if (title.NameWithoutNumber is not { } original)
            return title;

        var nameId = WhatsAppNames.IdOf(title.Name);
        if (file.KnownChats.Any(known => known.IdOfName == nameId))
            return new WhatsAppChatTitle(title.Name);

        FileMessages? messages = null;
        foreach (var known in file.KnownChats.Where(known => known.IdOfName == title.CopyOfNameId))
        {
            // Of a chat with one person the file holds the owner's messages alone, or its partner would have told the name.
            if (known.Kind != ConversationKind.Group)
                return new WhatsAppChatTitle(original);

            messages ??= FileMessages.Of(chat, original, file, zone);
            if (await messages.AreOfAsync(known, cancellationToken).ConfigureAwait(false))
                return new WhatsAppChatTitle(original);
        }

        return title;
    }

    /// <summary>The file's messages under the ids the known group's rows have, should it be the same group.</summary>
    private sealed class FileMessages
    {
        private readonly ILookup<(DateTime Minute, string Text, DtoMediaType Media), string> _authorsByMessage;
        private readonly HashSet<string> _members;
        private readonly DateTime? _first;
        private readonly DateTime? _last;
        private readonly HashSet<string> _ownerIds;
        private readonly bool _isOwnerKnown;

        private FileMessages(List<(DateTime Minute, string Text, DtoMediaType Media, string AuthorId)> messages, HashSet<string> ownerIds, bool isOwnerKnown)
        {
            _authorsByMessage = messages.ToLookup(message => (message.Minute, message.Text, message.Media), message => message.AuthorId);
            _ownerIds = ownerIds;
            _members = [.. messages.Select(message => message.AuthorId).Where(id => !_ownerIds.Contains(id))];
            _first = messages.Count > 0 ? messages.Min(message => message.Minute) : null;
            _last = messages.Count > 0 ? messages.Max(message => message.Minute) : null;
            _isOwnerKnown = isOwnerKnown;
        }

        public static FileMessages Of(WhatsAppChat chat, string title, ExportFile file, TimeZoneInfo zone)
        {
            var cast = WhatsAppChatCast.Of(chat, title, WhatsAppAccount.Of(file.KnownOwner, file.IsKnownOwnerPicked), knownChats: file.KnownChats);
            var clock = new WhatsAppClock(zone);
            var messages = new List<(DateTime, string, DtoMediaType, string)>();
            var ownerIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in chat.Entries)
            {
                // The clock reads each time by the ones before it.
                var minute = MinuteOf(clock.Stamp(entry.Time).Utc);
                if (entry is not { Kind: WhatsAppEntryKind.Message, Author: { } author })
                    continue;

                var authorId = cast.UserOf(author).Id.Id;
                messages.Add((minute, entry.Text ?? string.Empty, WhatsAppMessages.TypeOf(entry.Media), authorId));

                // A group read before anything told the owner holds the owner's messages under the id of the name.
                if (authorId == cast.Owner?.Id.Id)
                    ownerIds.UnionWith([authorId, WhatsAppNames.IdOf(author)]);
            }

            return new FileMessages(messages, ownerIds, isOwnerKnown: cast.Owner is not null || file.KnownOwner is not null);
        }

        public async Task<bool> AreOfAsync(ExportKnownChat known, CancellationToken cancellationToken)
        {
            DateTime? knownFirst = null;
            DateTime? knownLast = null;
            var sharedMembers = new HashSet<string>(StringComparer.Ordinal);
            await foreach (var row in known.ReadMessagesAsync(cancellationToken).ConfigureAwait(false))
            {
                if (string.IsNullOrEmpty(row.FromId))
                    continue;

                var minute = MinuteOf(row.Date);
                if (_authorsByMessage[(minute, row.Text ?? string.Empty, row.Media.Type)].Any(author => IsSameAuthor(author, row.FromId)))
                    return true;

                knownFirst = knownFirst is { } first && first <= minute ? first : minute;
                knownLast = knownLast is { } last && last >= minute ? last : minute;
                if (_members.Contains(row.FromId))
                    sharedMembers.Add(row.FromId);
            }

            // While nothing tells which of them the owner is, one shared author may be the owner.
            return (_last < knownFirst || knownLast < _first) && sharedMembers.Count > (_isOwnerKnown ? 0 : 1);
        }

        private bool IsSameAuthor(string author, string knownAuthor) =>
            author == knownAuthor || (_ownerIds.Contains(author) && _ownerIds.Contains(knownAuthor));

        private static DateTime MinuteOf(DateTime utc) => new(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerMinute));
    }
}
