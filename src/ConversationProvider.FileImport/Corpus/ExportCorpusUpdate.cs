using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>
/// How a staged import becomes the corpus in use. The export of an account replaces the corpus whole — a chat it no
/// longer holds is gone, since an unticked chat and a left one cannot be told apart. The export of one chat adds that
/// chat or replaces it and leaves the rest — or, where the file holds only a stretch of its chat, replaces the chat
/// within the file's own span of time (<see cref="ExportChatStretches"/>); the exports of several chats come in together
/// the same way, one after another in the order given. A part of an export of several files replaces the part of its number whole,
/// leaves the other parts, and the corpus is assembled from them anew (<see cref="ExportCorpusJoin"/>). Nothing changes
/// before the commit, and a chat whose content is the same as before keeps its stamp, so what was built on it stays
/// current.
/// </summary>
internal static class ExportCorpusUpdate
{
    /// <param name="staged">One file, the exports of single chats chosen together, or parts of an export of several
    /// files that come in together.</param>
    public static async Task<ExportCorpusPreview> PreviewAsync(
        ExportCorpusStore store, ExportCorpus? current, IReadOnlyList<StagedExport> staged, DtoUser? owner, CancellationToken cancellationToken)
    {
        var plan = await PlanAsync(store, current, staged, owner, cancellationToken).ConfigureAwait(false);
        return new ExportCorpusPreview(plan.Changes, plan.Summary);
    }

    /// <summary><see cref="ApplyAsync{TServed}"/> of a corpus served as it is committed.</summary>
    public static Task<(ExportCorpus Corpus, ConversationChanges Changes)> ApplyAsync(
        ExportCorpusStore store, bool isCorpusExpected, IReadOnlyList<StagedExport> staged, DtoUser? owner, ExportOwnerSource ownerSource,
        DateTime importedAtUtc, CancellationToken cancellationToken) =>
        ApplyAsync(store, isCorpusExpected, staged, owner, ownerSource, importedAtUtc, corpus => corpus, cancellationToken);

    /// <summary>Commits <paramref name="staged"/> over the corpus in the store. It fails only before the commit, which
    /// leaves the store as it was; the rows the staged files were read into are then the caller's to drop.</summary>
    /// <param name="isCorpusExpected">The caller knows of a corpus in the store: one that is not found there is lost,
    /// never a first import to start afresh from.</param>
    /// <param name="staged">One file, the exports of single chats chosen together, or parts of an export of several
    /// files that come in together.</param>
    /// <param name="owner">Whose the corpus is from now on; null when no author is the account's own.</param>
    /// <param name="serve">What the committed corpus is served as (<see cref="ExportCorpusStore.CommitAsync{TServed}"/>).</param>
    public static async Task<(TServed Served, ConversationChanges Changes)> ApplyAsync<TServed>(
        ExportCorpusStore store, bool isCorpusExpected, IReadOnlyList<StagedExport> staged, DtoUser? owner, ExportOwnerSource ownerSource,
        DateTime importedAtUtc, Func<ExportCorpus, TServed> serve, CancellationToken cancellationToken)
    {
        var current = await store.ReadCorpusAsync(cancellationToken).ConfigureAwait(false);
        if (current is null && isCorpusExpected)
            throw new IOException("The imported export in use is not in the store.");

        var plan = await PlanAsync(store, current, staged, owner, cancellationToken).ConfigureAwait(false);

        // A chat joined anew is written under a token of the commit's own, which it takes with it should it fail.
        var writer = store.OpenWriter(ExportCorpusKeys.NewToken(new DateTimeOffset(DateTime.SpecifyKind(importedAtUtc, DateTimeKind.Utc))));
        ExportCorpusMeta meta;
        TServed served;
        try
        {
            var chats = new List<ExportCorpusChat>(plan.Chats.Count);
            foreach (var chat in plan.Chats)
            {
                if (chat.Write is { } write)
                {
                    await write(store, writer, cancellationToken).ConfigureAwait(false);
                    chats.Add(chat.Entry.Chat with { Token = writer.Token });
                }
                else
                {
                    chats.Add(chat.Entry.Chat);
                }
            }

            meta = new ExportCorpusMeta
            {
                SchemaVersion = ExportCorpusMeta.CurrentSchemaVersion,
                Owner = owner,
                OwnerSource = ownerSource,
                ImportedAtUtc = importedAtUtc,
                Summary = plan.Summary,
                Chats = chats,
                Parts = plan.Parts,
            };

            served = await store.CommitAsync(meta, plan.Conversations, serve, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await store.DeleteImportAsync(writer.Token, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        // Only what the commit itself let go — the chats it replaced, and the files it wrote into a chat anew: rows of
        // another file still being read beside this one stay.
        var replaced = current?.Meta.ReferencedChats.Select(chat => chat.Key).ToHashSet() ?? [];
        replaced.UnionWith(staged.SelectMany(file => file.Chats).Select(chat => chat.Key));
        await store.DeleteUnreferencedAsync(meta, replaced.Contains, CancellationToken.None).ConfigureAwait(false);
        return (served, plan.Changes);
    }

    private static async Task<UpdatePlan> PlanAsync(
        ExportCorpusStore store, ExportCorpus? current, IReadOnlyList<StagedExport> staged, DtoUser? owner, CancellationToken cancellationToken)
    {
        var before = current is null ? [] : ExportCorpusEntry.Of(current.Chats, current.Conversations);
        if (staged is [{ Summary.Part: 0 } file])
            return await FilePlanAsync(store, before, file, owner, cancellationToken).ConfigureAwait(false);

        if (staged.Count > 1 && staged.All(file => file.Summary is { Part: 0, IsSingleChat: true }))
            return await ChatFilesPlanAsync(store, before, staged, owner, cancellationToken).ConfigureAwait(false);

        if (staged.Count == 0 || staged.Any(file => file.Summary.Part == 0))
            throw new ArgumentException("A file that is a whole export comes in on its own.", nameof(staged));

        return await PartsPlanAsync(store, current, before, staged, owner, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<UpdatePlan> FilePlanAsync(
        ExportCorpusStore store, List<ExportCorpusEntry> before, StagedExport staged, DtoUser? owner, CancellationToken cancellationToken)
    {
        var brought = ExportCorpusEntry.Of(staged.Chats, staged.Conversations);

        // The export of one chat lays the chat over what is kept; that of an account starts afresh.
        var after = staged.Summary.IsSingleChat ? new List<ExportCorpusEntry>(before) : [];
        var stretched = new Dictionary<ExportCorpusEntry, StretchedChat>(ReferenceEqualityComparer.Instance);
        foreach (var entry in brought)
            await LayOverAsync(store, after, stretched, entry, cancellationToken).ConfigureAwait(false);

        var conversations = ExportCorpusEntry.ConversationsOf(after);
        var changes = ChangesOf(before, after, PlacedOf(after, brought));
        return new UpdatePlan(
            PlannedOf(after, stretched),
            conversations,
            staged.Summary.IsSingleChat
                ? staged.Summary.CountedOver(after, owner, changes.DataEndsAtUtc)
                : staged.Summary with { Messages = ExportCorpusEntry.PeopleMessagesOf(after), MemberEvents = ExportCorpusEntry.MemberEventsOf(after) },
            changes,
            Parts: null);
    }

    // Each file lays its chat over what is kept and over the files before it, so of two files of one chat the later one stays.
    private static async Task<UpdatePlan> ChatFilesPlanAsync(
        ExportCorpusStore store, List<ExportCorpusEntry> before, IReadOnlyList<StagedExport> staged, DtoUser? owner,
        CancellationToken cancellationToken)
    {
        var after = new List<ExportCorpusEntry>(before);
        var stretched = new Dictionary<ExportCorpusEntry, StretchedChat>(ReferenceEqualityComparer.Instance);
        List<ExportCorpusEntry> brought = [.. staged.SelectMany(file => ExportCorpusEntry.Of(file.Chats, file.Conversations))];
        foreach (var entry in brought)
            await LayOverAsync(store, after, stretched, entry, cancellationToken).ConfigureAwait(false);

        var conversations = ExportCorpusEntry.ConversationsOf(after);
        var changes = ChangesOf(before, after, PlacedOf(after, brought));
        var filesByChat = staged.GroupBy(file => file.Chats.Select(chat => (chat.Kind, chat.Id)).First(), file => file.Summary);
        var passedOver = ExportSummary.PassedOverOf(filesByChat.Select(files => ExportSummary.PassedOverOfOneChat([.. files]))) with
        {
            Owner = owner,
            IsOwnerDerived = !staged.Any(file => file.Summary is { Owner: not null, IsOwnerDerived: false }),
            IsSingleChat = true,
        };

        return new UpdatePlan(
            PlannedOf(after, stretched),
            conversations,
            passedOver.CountedOver(after, owner, changes.DataEndsAtUtc),
            changes,
            Parts: null);
    }

    // A file that holds a stretch of its chat keeps what the chat held outside its span; any other takes the chat's place.
    private static async Task LayOverAsync(
        ExportCorpusStore store, List<ExportCorpusEntry> entries, Dictionary<ExportCorpusEntry, StretchedChat> stretched,
        ExportCorpusEntry entry, CancellationToken cancellationToken)
    {
        var placed = entries.FindIndex(entry.IsSameChatAs);
        if (placed < 0)
        {
            entries.Add(entry);
            return;
        }

        var kept = entries[placed];
        var joined = await ExportChatStretches
            .JoinAsync(store, kept, stretched.GetValueOrDefault(kept), entry, cancellationToken)
            .ConfigureAwait(false);
        entries[placed] = joined?.Entry ?? entry;
        if (joined is not null)
            stretched[joined.Entry] = joined;
    }

    // The chats the files brought as the corpus would hold them: a file's own, or the chat it was joined into.
    private static List<ExportCorpusEntry> PlacedOf(List<ExportCorpusEntry> after, List<ExportCorpusEntry> brought) =>
        [.. after.Where(placed => brought.Exists(placed.IsSameChatAs))];

    private static List<PlannedChat> PlannedOf(List<ExportCorpusEntry> after, Dictionary<ExportCorpusEntry, StretchedChat> stretched) =>
        [.. after.Select(entry => new PlannedChat(entry, stretched.TryGetValue(entry, out var chat) ? chat.WriteAsync : null))];

    private static async Task<UpdatePlan> PartsPlanAsync(
        ExportCorpusStore store, ExportCorpus? current, List<ExportCorpusEntry> before, IReadOnlyList<StagedExport> staged, DtoUser? owner,
        CancellationToken cancellationToken)
    {
        var replacedParts = staged.Select(file => file.Summary.Part).ToHashSet();
        List<ExportCorpusPart> parts =
        [
            .. (current?.Meta.Parts ?? []).Where(part => !replacedParts.Contains(part.Number)),
            .. staged.Select(ExportCorpusPart.Of),
        ];
        parts.Sort((left, right) => left.Number.CompareTo(right.Number));

        var assembly = ExportCorpusJoin.Assemble(parts);
        var planned = new List<PlannedChat>(assembly.Count);
        var seamDuplicates = 0;
        foreach (var chat in assembly)
        {
            if (!chat.IsJoined)
            {
                planned.Add(new PlannedChat(chat.First, Write: null));
                continue;
            }

            var seam = await chat.CountSeamAsync(store, cancellationToken).ConfigureAwait(false);
            seamDuplicates += seam.Duplicates.Sum();
            var entry = chat.EntryOf(seam);

            // The halves it was already made of leave its rows as they are.
            planned.Add(before.Find(entry.IsSameChatAs) is { Chat: { Token: { } token, ContentStamp: { } stamp } } && stamp == entry.Chat.ContentStamp
                ? new PlannedChat(entry with { Chat = entry.Chat with { Token = token } }, Write: null)
                : new PlannedChat(entry, (rows, writer, cancellation) => chat.WriteAsync(rows, writer, seam, cancellation)));
        }

        List<ExportCorpusEntry> after = [.. planned.Select(chat => chat.Entry)];
        var conversations = ExportCorpusEntry.ConversationsOf(after);
        var changes = ChangesOf(before, after, after);
        var passedOver = ExportSummary.PassedOverOf(parts.Select(part => part.Summary)) with
        {
            Owner = owner,
            IsOwnerDerived = !parts.Exists(part => part.Summary is { Owner: not null, IsOwnerDerived: false }),
            Parts = [.. parts.Select(part => part.Number)],
            SeamDuplicates = seamDuplicates,
            JoinedChats = assembly.Count(chat => chat.IsJoined),
        };

        return new UpdatePlan(planned, conversations, passedOver.CountedOver(after, owner, changes.DataEndsAtUtc), changes, parts);
    }

    /// <param name="incoming">The chats the file brought, of those <paramref name="after"/> holds.</param>
    private static ConversationChanges ChangesOf(List<ExportCorpusEntry> before, List<ExportCorpusEntry> after, List<ExportCorpusEntry> incoming)
    {
        var updated = new List<ChangedConversation>();
        var added = new List<ChangedConversation>();
        var unchanged = 0;
        foreach (var entry in incoming)
        {
            var index = before.FindIndex(entry.IsSameChatAs);
            if (index < 0)
                added.Add(entry.Change);
            // The stamp holds the messages alone, so a contact renamed in the source keeps it: only the name tells.
            else if (entry.Chat.ContentStamp is { } stamp && stamp == before[index].Chat.ContentStamp
                     && entry.Change.Name == before[index].Change.Name)
                unchanged++;
            else
                updated.Add(entry.Change);
        }

        return new ConversationChanges
        {
            Updated = updated,
            Added = added,
            Removed = [.. before.Where(entry => !after.Exists(entry.IsSameChatAs)).Select(entry => entry.Change)],
            Unchanged = unchanged,
            DataEndsAtUtc = after.Max(entry => entry.Source.LastMessageDate) is { } latest ? AsUtc(latest) : null,
        };
    }

    // A date read back from the corpus comes without its kind, and a store that takes it for local time moves it.
    private static DateTime AsUtc(DateTime date) => date.Kind == DateTimeKind.Utc ? date : DateTime.SpecifyKind(date, DateTimeKind.Utc);

    /// <param name="Write">Set for a chat joined anew, whose rows the commit writes.</param>
    private sealed record PlannedChat(ExportCorpusEntry Entry, Func<ExportCorpusStore, ExportCorpusWriter, CancellationToken, Task>? Write);

    /// <param name="Parts">Null for a corpus of whole exports.</param>
    private sealed record UpdatePlan(
        IReadOnlyList<PlannedChat> Chats,
        DtoUserConversations Conversations,
        ExportSummary Summary,
        ConversationChanges Changes,
        IReadOnlyList<ExportCorpusPart>? Parts);
}

/// <param name="Summary">Of the corpus the file would leave.</param>
internal sealed record ExportCorpusPreview(ConversationChanges Changes, ExportSummary Summary);
