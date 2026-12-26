using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Globalization;
using System.Runtime.CompilerServices;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>
/// A chat kept from files that each hold a stretch of it (<see cref="ExportConversation.IsStretch"/>). A file is believed
/// within its own span, from the moment of its first message to the moment of its last: what the chat kept before that
/// span and after it stays, and within it the chat is the file's. A moment is the least time both tell: a second, or a
/// minute where either writes no seconds and so puts every message of a minute at its start — within one the two cannot
/// be laid over one another. A file that takes only the latest messages starts in the middle of such a moment, and one
/// made in the middle of it ends there: a moment at an edge of the span goes to whichever side holds more messages of it.
/// </summary>
internal static class ExportChatStretches
{
    private const int PageSize = ExportCorpusKeys.MessagesPerPage;

    /// <param name="kept">The chat as the corpus has it so far.</param>
    /// <param name="keptStretches">Set when <paramref name="kept"/> is itself joined and not written yet.</param>
    /// <returns>Null when the file takes the chat's place whole: it is no stretch, it covers all that is kept, the two
    /// were read in zones of different rules, or the ids of what would stay do not lie below its first and above its
    /// last, as ids that grow with time do.</returns>
    public static async Task<StretchedChat?> JoinAsync(
        ExportCorpusStore store, ExportCorpusEntry kept, StretchedChat? keptStretches, ExportCorpusEntry file, CancellationToken cancellationToken)
    {
        if (!file.Chat.IsStretch || file.StoredMessages == 0 || file.Source.LastMessageDate is not { } fileEnd
            || !ExportRetiming.AreReadAlike(kept.Chat, file.Chat))
        {
            return null;
        }

        var first = (await store.ReadRequiredPageAsync(file.Chat.Key, 0, cancellationToken).ConfigureAwait(false))[0];
        var grain = TellsSeconds(kept) && TellsSeconds(file) ? TimeSpan.FromSeconds(1) : TimeSpan.FromMinutes(1);
        var span = new FileSpan(MomentOf(first.Date, grain), MomentOf(fileEnd, grain), grain);

        IReadOnlyList<ChatStretch> ofKept = keptStretches?.Stretches ?? [new ChatStretch(kept, 0, kept.StoredMessages)];
        var keptParts = await SpanParts.OfAsync(store, ofKept, span, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ChatStretch> ofFile = [new ChatStretch(file, 0, file.StoredMessages)];
        var fileParts = await SpanParts.OfAsync(store, ofFile, span, cancellationToken).ConfigureAwait(false);

        // Within one moment there is no telling an edge from the other; and the file's last messages are of its last
        // moment unless one that came late closes it.
        var keepsFirstMoment = !span.IsOneMoment && keptParts.First.Count > fileParts.First.Count;
        var keepsLastMoment = !span.IsOneMoment && fileParts.Last.Count > 0 && keptParts.Last.Count > fileParts.Last.Count;
        if (fileParts.Middle.Count == 0 && keepsFirstMoment && keepsLastMoment)
            (keepsFirstMoment, keepsLastMoment) = (false, false);

        var before = keepsFirstMoment ? StretchTally.Of(keptParts.Before, keptParts.First) : keptParts.Before;
        var after = keepsLastMoment ? StretchTally.Of(keptParts.Last, keptParts.After) : keptParts.After;
        if (before.Count == 0 && after.Count == 0)
            return null;

        var within = StretchTally.Of(
            keepsFirstMoment ? StretchTally.None : fileParts.First, fileParts.Middle, keepsLastMoment ? StretchTally.None : fileParts.Last);
        if ((before.LastId is { } lastBefore && !IsBelow(lastBefore, within.FirstId))
            || (after.FirstId is { } firstAfter && !IsBelow(within.LastId, firstAfter)))
        {
            return null;
        }

        var keptCount = ofKept.Sum(stretch => stretch.To - stretch.From);
        var fileFrom = keepsFirstMoment ? fileParts.First.Count : 0;
        IReadOnlyList<ChatStretch> joined =
        [
            .. Slice(ofKept, 0, before.Count),
            .. Slice(ofFile, fileFrom, fileFrom + within.Count),
            .. Slice(ofKept, keptCount - after.Count, keptCount),
        ];

        var all = StretchTally.Of(before, within, after);
        var roster = await RosterAsync(store, kept, keptStretches, file, cancellationToken).ConfigureAwait(false);
        var stamp = StampOf(joined);
        var counts = new ExportRowCounts(
            all.Count, all.ServiceMessages, all.MemberEvents, all.LastId, all.LatestDate, stamp,
            MembersCount: roster.Users.Count > 0 ? roster.Users.Count : null);

        // The file's row of the list is the newest word on the chat's name and people; of what its messages carry the
        // joined chat tells only what both of its sources do.
        var source = WithData(file.Source.WithCounts(counts), kept.Source.Data);
        return new StretchedChat(joined, new ExportCorpusEntry(file.Chat with { Token = null, ContentStamp = stamp }, source), roster);
    }

    public static async IAsyncEnumerable<DtoMessage> MessagesAsync(
        ExportCorpusStore store, IReadOnlyList<ChatStretch> stretches, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var stretch in stretches)
        {
            await foreach (var message in MessagesAsync(store, stretch, cancellationToken).ConfigureAwait(false))
                yield return message;
        }
    }

    public static async IAsyncEnumerable<DtoMessage> MessagesAsync(
        ExportCorpusStore store, ChatStretch stretch, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var pageIndex = stretch.From / PageSize; pageIndex * PageSize < stretch.To; pageIndex++)
        {
            var page = await store.ReadRequiredPageAsync(stretch.Source.Chat.Key, pageIndex, cancellationToken).ConfigureAwait(false);
            var pageStart = pageIndex * PageSize;
            for (var index = Math.Max(stretch.From - pageStart, 0); index < page.Count && pageStart + index < stretch.To; index++)
                yield return page[index];
        }
    }

    private static DateTime MomentOf(DateTime time, TimeSpan grain) => new(time.Ticks - (time.Ticks % grain.Ticks), time.Kind);

    private static bool TellsSeconds(ExportCorpusEntry entry) => entry.Source.Data is { } data && data.HasFlag(ProviderData.Seconds);

    /// <summary>The messages from <paramref name="from"/> up to, not including, <paramref name="to"/>, counted from the
    /// oldest of <paramref name="stretches"/>.</summary>
    private static IEnumerable<ChatStretch> Slice(IReadOnlyList<ChatStretch> stretches, int from, int to)
    {
        var start = 0;
        foreach (var stretch in stretches)
        {
            var length = stretch.To - stretch.From;
            var sliceFrom = Math.Max(from, start);
            var sliceTo = Math.Min(to, start + length);
            if (sliceFrom < sliceTo)
                yield return stretch with { From = stretch.From + sliceFrom - start, To = stretch.From + sliceTo - start };

            start += length;
        }
    }

    private static bool IsBelow(string? id, string? other) =>
        ExportMessageNumbers.Of(id) is { } lower && ExportMessageNumbers.Of(other) is { } upper && lower < upper;

    // The file's people first: its names for them are the newer ones.
    private static async Task<DtoChatRoster> RosterAsync(
        ExportCorpusStore store, ExportCorpusEntry kept, StretchedChat? keptStretches, ExportCorpusEntry file, CancellationToken cancellationToken)
    {
        if (file.Chat.Kind != ConversationKind.Group)
            return new DtoChatRoster();

        var ofFile = await store.ReadRosterAsync(file.Chat.Key, cancellationToken).ConfigureAwait(false);
        var ofKept = keptStretches?.Roster ?? await store.ReadRosterAsync(kept.Chat.Key, cancellationToken).ConfigureAwait(false);
        return ExportRosters.Joined(ofFile, ofKept);
    }

    private static string? StampOf(IReadOnlyList<ChatStretch> stretches) =>
        ExportContentStamp.OfStamps(stretches.Select(stretch => stretch.Source.Chat.ContentStamp is { } stamp
            ? string.Create(CultureInfo.InvariantCulture, $"{stamp}:{stretch.From}:{stretch.To}")
            : null));

    private static IConversationSource WithData(IConversationSource source, ProviderData? keptData)
    {
        if (source.Data is not { } data || keptData is not { } other)
            return source;

        return source switch
        {
            DtoDialog dialog => dialog with { Data = data & other },
            DtoChat chat => chat with { Data = data & other },
            _ => source,
        };
    }

    /// <param name="Grain">The length of a moment.</param>
    private readonly record struct FileSpan(DateTime FirstMoment, DateTime LastMoment, TimeSpan Grain)
    {
        public bool IsOneMoment => FirstMoment == LastMoment;

        public DateTime End => LastMoment + Grain;

        public bool IsOfFirstMoment(DtoMessage message) => MomentOf(message.Date, Grain) == FirstMoment;

        public bool IsOfLastMoment(DtoMessage message) => MomentOf(message.Date, Grain) == LastMoment;
    }

    /// <summary>
    /// A chat's messages by where they stand to a file's span, in their own order: before it, the run of its first
    /// moment, what follows, the run of its last moment that closes it, and after it. By place and not by time alone,
    /// as a message that came late stands among newer ones.
    /// </summary>
    private sealed record SpanParts(StretchTally Before, StretchTally First, StretchTally Middle, StretchTally Last, StretchTally After)
    {
        public static async Task<SpanParts> OfAsync(
            ExportCorpusStore store, IReadOnlyList<ChatStretch> stretches, FileSpan span, CancellationToken cancellationToken)
        {
            var (before, first, middle, last, after) = (new StretchTally(), new StretchTally(), new StretchTally(), new StretchTally(), new StretchTally());
            var part = before;
            await foreach (var message in MessagesAsync(store, stretches, cancellationToken).ConfigureAwait(false))
            {
                if (part == before && message.Date >= span.FirstMoment)
                    part = first;

                if (part == first && !span.IsOfFirstMoment(message))
                    part = middle;

                if (part == middle && message.Date >= span.End)
                    part = after;

                if (part != middle)
                {
                    part.Add(message);
                }
                else if (span.IsOfLastMoment(message))
                {
                    last.Add(message);
                }
                else
                {
                    middle.Add(last);
                    last = new StretchTally();
                    middle.Add(message);
                }
            }

            return new SpanParts(before, first, middle, last, after);
        }
    }

    private sealed class StretchTally
    {
        public static StretchTally None { get; } = new();

        public int Count { get; private set; }

        public int ServiceMessages { get; private set; }

        public int MemberEvents { get; private set; }

        public string? FirstId { get; private set; }

        public string? LastId { get; private set; }

        public DateTime? LatestDate { get; private set; }

        /// <summary>Of the given runs of messages, oldest first, as one.</summary>
        public static StretchTally Of(params ReadOnlySpan<StretchTally> runs)
        {
            var all = new StretchTally();
            foreach (var run in runs)
                all.Add(run);

            return all;
        }

        public void Add(DtoMessage message)
        {
            Count++;
            FirstId ??= message.MessageId;
            LastId = message.MessageId;
            if (LatestDate is not { } latest || message.Date > latest)
                LatestDate = message.Date;

            if (ExportCorpusChat.IsServiceMessage(message))
                ServiceMessages++;

            if (ExportCorpusChat.IsMemberEvent(message))
                MemberEvents++;
        }

        public void Add(StretchTally later)
        {
            Count += later.Count;
            ServiceMessages += later.ServiceMessages;
            MemberEvents += later.MemberEvents;
            FirstId ??= later.FirstId;
            LastId = later.LastId ?? LastId;
            if (later.LatestDate is { } other && (LatestDate is not { } latest || other > latest))
                LatestDate = other;
        }
    }
}

/// <summary>The messages of <paramref name="Source"/>'s rows from <paramref name="From"/> up to, not including,
/// <paramref name="To"/>, counted from the chat's oldest.</summary>
internal sealed record ChatStretch(ExportCorpusEntry Source, int From, int To);

/// <param name="Stretches">Oldest first; the rows they are read from stay as they are until the commit writes the chat
/// anew.</param>
/// <param name="Entry">The joined chat's row of the list, counted anew; its rows are yet to be named.</param>
/// <param name="Roster">Of a group: everyone its files' rosters name.</param>
internal sealed record StretchedChat(IReadOnlyList<ChatStretch> Stretches, ExportCorpusEntry Entry, DtoChatRoster Roster)
{
    public Task WriteAsync(ExportCorpusStore store, ExportCorpusWriter writer, CancellationToken cancellationToken) =>
        writer.WriteChatAsync(
            Entry.Chat.Kind, Entry.Chat.Id, ExportChatStretches.MessagesAsync(store, Stretches, cancellationToken), Roster, cancellationToken);
}
