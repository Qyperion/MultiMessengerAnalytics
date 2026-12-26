using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Runtime.CompilerServices;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>
/// The chats of an export of several files, assembled from its parts. A chat of one part is read from that part's rows
/// as they are. Chats of different parts that share a kind and a join key, the only one of them in each part, are one
/// chat (<see cref="AssembledChat"/>). A chat of a later part whose key finds no such chat stays a chat of its own; one
/// whose id an earlier part's chat already took, which the format is not to give, is left out.
/// </summary>
internal static class ExportCorpusJoin
{
    /// <param name="parts">Ascending by number.</param>
    public static IReadOnlyList<AssembledChat> Assemble(IReadOnlyList<ExportCorpusPart> parts)
    {
        var entries = parts.Select(part => (part.Number, Entries: ExportCorpusEntry.Of(part.Chats, part.Conversations))).ToList();

        var keyed = new Dictionary<(ConversationKind Kind, string Key), List<(int Part, ExportCorpusEntry Entry)>>();
        foreach (var (number, partEntries) in entries)
        {
            foreach (var entry in partEntries)
            {
                if (entry.Chat.JoinKey is not { } key)
                    continue;

                if (!keyed.TryGetValue((entry.Chat.Kind, key), out var holders))
                    keyed[(entry.Chat.Kind, key)] = holders = [];

                holders.Add((number, entry));
            }
        }

        var joinedByFirstHalf = new Dictionary<ExportCorpusEntry, List<ExportCorpusEntry>>(ReferenceEqualityComparer.Instance);
        var laterHalves = new HashSet<ExportCorpusEntry>(ReferenceEqualityComparer.Instance);
        foreach (var holders in keyed.Values)
        {
            if (holders.Count < 2 || holders.Select(holder => holder.Part).Distinct().Count() != holders.Count)
                continue;

            joinedByFirstHalf[holders[0].Entry] = [.. holders.Select(holder => holder.Entry)];
            laterHalves.UnionWith(holders.Skip(1).Select(holder => holder.Entry));
        }

        var chats = new List<AssembledChat>();
        var ids = new HashSet<(ConversationKind Kind, string Id)>();
        foreach (var (_, partEntries) in entries)
        {
            foreach (var entry in partEntries.Where(entry => !laterHalves.Contains(entry)))
            {
                if (ids.Add((entry.Chat.Kind, entry.Chat.Id)))
                    chats.Add(new AssembledChat(joinedByFirstHalf.GetValueOrDefault(entry) ?? [entry]));
            }
        }

        return chats;
    }
}

/// <summary>
/// One chat of the corpus. Joined from several parts, it takes the earliest part's id, kind and row of the list, then
/// the messages of each part in turn, those of a later part only after the last message so far: the ones up to it repeat
/// an earlier part. Its pages are written anew, with a page of each source in memory at a time.
/// </summary>
/// <param name="Halves">Ascending by part; one for a chat of a single part.</param>
internal sealed record AssembledChat(IReadOnlyList<ExportCorpusEntry> Halves)
{
    public ExportCorpusEntry First => Halves[0];

    public bool IsJoined => Halves.Count > 1;

    /// <summary>Of a joined chat, made of its halves' stamps, so it stays the same while none of them changes; null when a
    /// half has none.</summary>
    public string? ContentStamp
    {
        get
        {
            if (!IsJoined)
                return First.Chat.ContentStamp;

            return ExportContentStamp.OfStamps(Halves.Select(half => half.Chat.ContentStamp));
        }
    }

    public async Task<JoinSeam> CountSeamAsync(ExportCorpusStore store, CancellationToken cancellationToken)
    {
        var duplicates = new int[Halves.Count];
        var serviceDuplicates = new int[Halves.Count];
        var memberEventDuplicates = new int[Halves.Count];
        DateTime? end = MessagesOf(First) > 0 ? First.Source.LastMessageDate : null;
        for (var index = 1; index < Halves.Count; index++)
        {
            var half = Halves[index];
            if (end is { } seam)
            {
                (duplicates[index], serviceDuplicates[index], memberEventDuplicates[index]) =
                    await CountUpToAsync(store, half, seam, cancellationToken).ConfigureAwait(false);
            }

            if (MessagesOf(half) > duplicates[index])
                end = half.Source.LastMessageDate;
        }

        var rosters = new List<DtoChatRoster>(Halves.Count);
        if (First.Chat.Kind == ConversationKind.Group)
        {
            foreach (var half in Halves)
                rosters.Add(await store.ReadRosterAsync(half.Chat.Key, cancellationToken).ConfigureAwait(false));
        }

        return new JoinSeam(duplicates, serviceDuplicates, memberEventDuplicates, ExportRosters.Joined(rosters));
    }

    /// <summary>The joined chat's row of the list, counted anew; its rows are yet to be named.</summary>
    public ExportCorpusEntry EntryOf(JoinSeam seam)
    {
        List<int> kept = [.. Halves.Select((half, index) => MessagesOf(half) - seam.Duplicates[index])];
        var last = Halves[Math.Max(kept.FindLastIndex(count => count > 0), 0)].Source;
        var count = kept.Sum();
        var serviceMessages = Halves.Sum(half => half.Source.ServiceMessagesCount ?? 0) - seam.ServiceDuplicates.Sum();
        var memberEvents = Halves.Sum(half => half.Source.MemberEventsCount ?? 0) - seam.MemberEventDuplicates.Sum();
        var stamp = ContentStamp;
        var source = First.Source.WithCounts(new ExportRowCounts(
            count, serviceMessages, memberEvents, last.LastMessageId, last.LastMessageDate, stamp, MembersCount: seam.Roster.Users.Count));

        return new ExportCorpusEntry(
            First.Chat with { Token = null, ContentStamp = stamp, JoinKey = null }, source);
    }

    public Task WriteAsync(ExportCorpusStore store, ExportCorpusWriter writer, JoinSeam seam, CancellationToken cancellationToken) =>
        writer.WriteChatAsync(First.Chat.Kind, First.Chat.Id, KeptMessagesAsync(store, seam, cancellationToken), seam.Roster, cancellationToken);

    // A later half's messages up to the last one so far repeat an earlier half.
    private async IAsyncEnumerable<DtoMessage> KeptMessagesAsync(
        ExportCorpusStore store, JoinSeam seam, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var index = 0; index < Halves.Count; index++)
        {
            var repeats = seam.Duplicates[index];
            var partner = PartnerRenameOf(Halves[index]);
            await foreach (var message in MessagesAsync(store, Halves[index], cancellationToken).ConfigureAwait(false))
            {
                if (repeats > 0)
                {
                    repeats--;
                    continue;
                }

                if (partner is { } rename)
                    rename.ApplyTo(message);

                yield return message;
            }
        }
    }

    // Each part names the partner of a chat with one person by the chat's own id in it, so the partner of a later half
    // takes the id the joined chat keeps.
    private ExportOwnerSwap? PartnerRenameOf(ExportCorpusEntry half) =>
        First.Source is DtoDialog { Recipient: { Id.Id: { Length: > 0 } partnerId } partner }
        && half.Source is DtoDialog { Recipient.Id.Id: { Length: > 0 } halfPartnerId }
        && !string.Equals(partnerId, halfPartnerId, StringComparison.Ordinal)
            ? new ExportOwnerSwap(halfPartnerId, partner)
            : null;

    // A half's messages run oldest first, so its repeats are the ones it starts with.
    private static async Task<(int Count, int ServiceMessages, int MemberEvents)> CountUpToAsync(
        ExportCorpusStore store, ExportCorpusEntry half, DateTime seam, CancellationToken cancellationToken)
    {
        var count = 0;
        var serviceMessages = 0;
        var memberEvents = 0;
        await foreach (var message in MessagesAsync(store, half, cancellationToken).ConfigureAwait(false))
        {
            if (message.Date > seam)
                break;

            count++;
            if (ExportCorpusChat.IsServiceMessage(message))
                serviceMessages++;

            if (ExportCorpusChat.IsMemberEvent(message))
                memberEvents++;
        }

        return (count, serviceMessages, memberEvents);
    }

    private static IAsyncEnumerable<DtoMessage> MessagesAsync(ExportCorpusStore store, ExportCorpusEntry half, CancellationToken cancellationToken) =>
        ExportChatStretches.MessagesAsync(store, new ChatStretch(half, 0, MessagesOf(half)), cancellationToken);

    private static int MessagesOf(ExportCorpusEntry half) => half.Source.MessagesCount ?? 0;
}

/// <param name="Duplicates">By half: how many of its first messages are no later than the halves before it end.</param>
/// <param name="ServiceDuplicates">By half: how many of those are no one's messages.</param>
/// <param name="MemberEventDuplicates">By half: how many of those are joins, leaves and renames.</param>
/// <param name="Roster">Of a group: everyone its halves' rosters name, the earlier half's first.</param>
internal sealed record JoinSeam(
    IReadOnlyList<int> Duplicates, IReadOnlyList<int> ServiceDuplicates, IReadOnlyList<int> MemberEventDuplicates, DtoChatRoster Roster);
