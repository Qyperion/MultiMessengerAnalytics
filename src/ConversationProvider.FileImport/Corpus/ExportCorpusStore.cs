using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using ProtoBuf;

using Serilog;

using System.Globalization;
using System.Runtime.CompilerServices;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>
/// The imported export as rows of the session's provider data (layout in <see cref="ExportCorpusKeys"/>): a chat's
/// messages by ascending id, <see cref="ExportCorpusKeys.MessagesPerPage"/> to a page, the page number counted from the
/// oldest because an import streams a chat without knowing its length.
/// </summary>
internal sealed class ExportCorpusStore(IConversationProviderCache cache)
{
    public async Task<ExportCorpusMeta?> ReadMetaAsync(CancellationToken cancellationToken) =>
        await ReadAsync<ExportCorpusMeta>(ExportCorpusKeys.Meta, cancellationToken).ConfigureAwait(false) is { } meta ? Normalized(meta) : null;

    public async Task<DtoUserConversations?> ReadConversationsAsync(CancellationToken cancellationToken)
    {
        var stored = await ReadAsync<DtoUserConversations>(ExportCorpusKeys.Conversations, cancellationToken).ConfigureAwait(false);
        return stored is null ? null : Normalized(stored);
    }

    /// <returns><see langword="null"/> without a committed corpus of the current schema.</returns>
    /// <exception cref="IOException">The corpus is there, but its list of chats is not.</exception>
    public async Task<ExportCorpus?> ReadCorpusAsync(CancellationToken cancellationToken)
    {
        if (await ReadMetaAsync(cancellationToken).ConfigureAwait(false) is not { SchemaVersion: ExportCorpusMeta.CurrentSchemaVersion } meta)
            return null;

        return new ExportCorpus(meta, await RequireConversationsAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <exception cref="IOException">The corpus is there, but its list of chats is not.</exception>
    public async Task<DtoUserConversations> RequireConversationsAsync(CancellationToken cancellationToken) =>
        await ReadConversationsAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new IOException("The imported export has lost its list of chats.");

    public async Task<DtoChatRoster> ReadRosterAsync(ExportCorpusChatKey chat, CancellationToken cancellationToken)
    {
        var stored = await ReadAsync<DtoChatRoster>(ExportCorpusKeys.Roster(chat.Token, chat.ChatId), cancellationToken).ConfigureAwait(false);
        return new DtoChatRoster { Users = stored?.Users ?? [], Participants = stored?.Participants ?? [] };
    }

    /// <returns><see langword="null"/> when the page is not there.</returns>
    public async Task<List<DtoMessage>?> ReadPageAsync(ExportCorpusChatKey chat, int pageIndex, CancellationToken cancellationToken)
    {
        var page = await ReadAsync<ExportMessagePage>(ExportCorpusKeys.Page(chat.Token, chat.Kind, chat.ChatId, pageIndex), cancellationToken).ConfigureAwait(false);
        return page is null ? null : page.Messages ?? [];
    }

    /// <summary>A page the chat's count of messages calls for (<see cref="ExportCorpusKeys.PagesOf"/>).</summary>
    /// <exception cref="IOException">The page is not there.</exception>
    public async Task<List<DtoMessage>> ReadRequiredPageAsync(ExportCorpusChatKey chat, int pageIndex, CancellationToken cancellationToken) =>
        await ReadPageAsync(chat, pageIndex, cancellationToken).ConfigureAwait(false) ?? throw MissingPage(chat, pageIndex);

    /// <summary>Every row of the chat, oldest first, a page read as it is come to.</summary>
    /// <exception cref="IOException">A page is not there.</exception>
    public async IAsyncEnumerable<DtoMessage> ReadMessagesAsync(ExportCorpusEntry chat, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        for (var pageIndex = 0; pageIndex < ExportCorpusKeys.PagesOf(chat.StoredMessages); pageIndex++)
        {
            foreach (var message in await ReadRequiredPageAsync(chat.Chat.Key, pageIndex, cancellationToken).ConfigureAwait(false))
                yield return message;
        }
    }

    public ExportCorpusWriter OpenWriter(string token) => new(cache, token);

    /// <summary>Makes the corpus the one in use in a single write: until then the rows it names change nothing. The
    /// write is the last thing that can fail.</summary>
    /// <param name="serve">What the corpus is served as, made before the write: a corpus it cannot serve is never
    /// committed.</param>
    /// <returns>What <paramref name="serve"/> made of the corpus as a read of the store gives it from now on.</returns>
    public async Task<TServed> CommitAsync<TServed>(
        ExportCorpusMeta meta, DtoUserConversations conversations, Func<ExportCorpus, TServed> serve, CancellationToken cancellationToken)
    {
        var metaBytes = ExportCorpusWriter.Serialize(meta);
        var conversationsBytes = ExportCorpusWriter.Serialize(conversations);
        var committed = Normalized(Deserialize<ExportCorpusMeta>(metaBytes)) is { SchemaVersion: ExportCorpusMeta.CurrentSchemaVersion } stored
            ? new ExportCorpus(stored, Normalized(Deserialize<DtoUserConversations>(conversationsBytes)))
            : throw new ArgumentException("Only a corpus of the current schema with its summary is committed.", nameof(meta));
        var served = serve(committed);

        IReadOnlyList<(string Key, byte[] Bytes)> rows =
        [
            (ExportCorpusKeys.Conversations, conversationsBytes),
            (ExportCorpusKeys.Meta, metaBytes),
        ];

        if (!await cache.SetData(rows, cancellationToken).ConfigureAwait(false))
            throw new IOException("The list of imported chats could not be saved.");

        return served;
    }

    /// <summary>Copies the rows of <paramref name="chats"/> to the writer's store, under its token, as they are: every
    /// page each chat's count of messages calls for, and a group's roster where it has one.</summary>
    /// <exception cref="IOException">A page is not there, so the copy would pass for the whole chat.</exception>
    public async Task CopyChatRowsAsync(IReadOnlyList<ExportCorpusEntry> chats, ExportCorpusWriter writer, CancellationToken cancellationToken)
    {
        foreach (var entry in chats)
        {
            var chat = entry.Chat.Key;
            var pages = ExportCorpusKeys.PagesOf(entry.StoredMessages);
            for (var pageIndex = 0; pageIndex < pages; pageIndex++)
            {
                var page = await cache.GetData(ExportCorpusKeys.Page(chat.Token, chat.Kind, chat.ChatId, pageIndex), cancellationToken).ConfigureAwait(false);

                // A page holds a message at least, so a row of no bytes is one that lost them.
                if (page is not { Length: > 0 })
                    throw MissingPage(chat, pageIndex);

                await writer.WriteRowAsync(ExportCorpusKeys.Page(writer.Token, chat.Kind, chat.ChatId, pageIndex), page, cancellationToken).ConfigureAwait(false);
            }

            if (chat.Kind != ConversationKind.Group)
                continue;

            // A roster with no one in it is never written, and the missing row reads as one.
            if (await cache.GetData(ExportCorpusKeys.Roster(chat.Token, chat.ChatId), cancellationToken).ConfigureAwait(false) is { Length: > 0 } roster)
                await writer.WriteRowAsync(ExportCorpusKeys.Roster(writer.Token, chat.ChatId), roster, cancellationToken).ConfigureAwait(false);
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task DeleteImportAsync(string token, CancellationToken cancellationToken) =>
        cache.DeleteData(ExportCorpusKeys.Import(token), cancellationToken);

    /// <summary>Drops the rows no chat of <paramref name="meta"/> is read from, of those <paramref name="mayDelete"/>
    /// lets go: the chats a commit replaced or removed, imports abandoned before their commit.</summary>
    /// <remarks>Such rows only take space, so a failure to drop them is logged, not thrown: it must not undo the commit
    /// before, and a later open drops them.</remarks>
    public async Task DeleteUnreferencedAsync(
        ExportCorpusMeta meta, Func<ExportCorpusChatKey, bool> mayDelete, CancellationToken cancellationToken)
    {
        try
        {
            await DeleteUnreferencedRowsAsync(meta, mayDelete, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Rows of an imported export that nothing reads from were left in the store");
        }
    }

    private async Task DeleteUnreferencedRowsAsync(
        ExportCorpusMeta meta, Func<ExportCorpusChatKey, bool> mayDelete, CancellationToken cancellationToken)
    {
        var referenced = meta.ReferencedChats.Select(chat => chat.Key).ToHashSet();
        var kept = new List<string>();
        var unreferenced = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var key in await cache.GetDataKeys(ExportCorpusKeys.ImportPrefix, cancellationToken).ConfigureAwait(false))
        {
            if (!ExportCorpusKeys.TryParseChatRow(key, out var row) || referenced.Contains(row.Chat) || !mayDelete(row.Chat))
                kept.Add(key);
            else
                unreferenced.Add(row.IsRoster ? key : ExportCorpusKeys.ChatPages(row.Chat.Token, row.Chat.Kind, row.Chat.ChatId));
        }

        kept.Sort(StringComparer.Ordinal);
        foreach (var prefix in unreferenced)
        {
            // Rows go by prefix, and a roster key is a prefix of the roster of a longer id.
            if (!StartsAnyOf(kept, prefix))
                await cache.DeleteData(prefix, cancellationToken).ConfigureAwait(false);
        }
    }

    private static ExportCorpusMeta? Normalized(ExportCorpusMeta meta) => meta is not { Summary: { } summary }
        ? null
        : meta with
        {
            ImportedAtUtc = AsUtc(meta.ImportedAtUtc),
            Summary = Normalized(summary),
            Chats = meta.Chats ?? [],
            Parts = meta.Parts?.Select(part => part with
            {
                Summary = Normalized(part.Summary),
                Conversations = Normalized(part.Conversations),
                Chats = part.Chats ?? [],
            }).ToList(),
        };

    // An empty list is never written, so it comes back as null.
    private static ExportSummary Normalized(ExportSummary? summary) => summary is null
        ? new ExportSummary()
        : summary with
        {
            LatestMessageDate = summary.LatestMessageDate is { } latest ? AsUtc(latest) : null,
            UnknownChatTypes = summary.UnknownChatTypes ?? [],
            UnknownMessageTypes = summary.UnknownMessageTypes ?? [],
            UnknownActions = summary.UnknownActions ?? [],
            UnknownEntityTypes = summary.UnknownEntityTypes ?? [],
            UnknownKeys = summary.UnknownKeys ?? [],
            Parts = summary.Parts ?? [],
            UnknownFrames = summary.UnknownFrames ?? [],
            UnknownValues = summary.UnknownValues ?? [],
        };

    // A date comes back without its kind, and one taken for local time would move.
    private static DateTime AsUtc(DateTime date) => DateTime.SpecifyKind(date, DateTimeKind.Utc);

    private static DtoUserConversations Normalized(DtoUserConversations? stored) => new()
    {
        Dialogs = stored?.Dialogs ?? [],
        Chats = stored?.Chats ?? [],
        Channels = stored?.Channels ?? [],
    };

    private static bool StartsAnyOf(List<string> sortedKeys, string prefix)
    {
        var index = sortedKeys.BinarySearch(prefix, StringComparer.Ordinal);
        if (index < 0)
            index = ~index;

        return index < sortedKeys.Count && sortedKeys[index].StartsWith(prefix, StringComparison.Ordinal);
    }

    private static IOException MissingPage(ExportCorpusChatKey chat, int pageIndex) =>
        new(string.Create(CultureInfo.InvariantCulture, $"Page {pageIndex} of the imported chat '{chat.ChatId}' cannot be read."));

    // A row of no bytes is there: it is what an object of nothing but empty lists is written as.
    private async Task<T?> ReadAsync<T>(string key, CancellationToken cancellationToken)
        where T : class =>
        await cache.GetData(key, cancellationToken).ConfigureAwait(false) is { } bytes ? Deserialize<T>(bytes) : null;

    private static T Deserialize<T>(byte[] bytes) => Serializer.Deserialize<T>(bytes.AsSpan());
}

[ProtoContract(SkipConstructor = true)]
internal sealed class ExportMessagePage
{
    [ProtoMember(1)] public List<DtoMessage>? Messages { get; set; }
}
