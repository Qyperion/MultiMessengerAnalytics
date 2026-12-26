using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using ProtoBuf;

using System.Security.Cryptography;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>The rows of one import on their way to the store under its token, saved a batch at a time: saving each on
/// its own made an import ten times slower than reading its file. A row can be read back only after
/// <see cref="FlushAsync"/>.</summary>
internal sealed class ExportCorpusWriter(IConversationProviderCache cache, string token)
{
    public const int RowsPerBatch = 50;

    // A page of long posts runs to hundreds of kilobytes, so the batch is bounded in bytes as well.
    private const int BytesPerBatch = 4 * 1024 * 1024;

    private readonly List<(string Key, byte[] Bytes)> _rows = new(RowsPerBatch);
    private long _bytes;

    public string Token => token;

    public ValueTask WriteRosterAsync(string chatId, DtoChatRoster roster, CancellationToken cancellationToken) =>
        AddAsync(ExportCorpusKeys.Roster(token, chatId), Serialize(roster), cancellationToken);

    /// <returns>A digest of the page as stored, for the stamp of its chat's content.</returns>
    public async ValueTask<byte[]> WritePageAsync(
        ConversationKind kind, string conversationId, int pageIndex, List<DtoMessage> messages, CancellationToken cancellationToken)
    {
        var bytes = Serialize(new ExportMessagePage { Messages = messages });
        await AddAsync(ExportCorpusKeys.Page(token, kind, conversationId, pageIndex), bytes, cancellationToken).ConfigureAwait(false);
        return SHA256.HashData(bytes);
    }

    /// <summary>A chat's messages, oldest first, in pages of <see cref="ExportCorpusKeys.MessagesPerPage"/>, and a group's
    /// roster, all saved before it returns.</summary>
    public async Task WriteChatAsync(
        ConversationKind kind, string conversationId, IAsyncEnumerable<DtoMessage> messages, DtoChatRoster roster, CancellationToken cancellationToken)
    {
        var page = new List<DtoMessage>(ExportCorpusKeys.MessagesPerPage);
        var pageIndex = 0;
        await foreach (var message in messages.ConfigureAwait(false))
        {
            page.Add(message);
            if (page.Count == ExportCorpusKeys.MessagesPerPage)
            {
                await WritePageAsync(kind, conversationId, pageIndex++, page, cancellationToken).ConfigureAwait(false);
                page.Clear();
            }
        }

        if (page.Count > 0)
            await WritePageAsync(kind, conversationId, pageIndex, page, cancellationToken).ConfigureAwait(false);

        if (kind == ConversationKind.Group)
            await WriteRosterAsync(conversationId, roster, cancellationToken).ConfigureAwait(false);

        await FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The pages of a chat, both those still waiting for the batch and those already saved.</summary>
    public async Task DropChatAsync(ConversationKind kind, string conversationId, CancellationToken cancellationToken)
    {
        var pages = ExportCorpusKeys.ChatPages(token, kind, conversationId);
        bool IsPage((string Key, byte[] Bytes) row) => row.Key.StartsWith(pages, StringComparison.Ordinal);

        _bytes -= _rows.Where(IsPage).Sum(row => (long)row.Bytes.Length);
        _rows.RemoveAll(IsPage);
        await cache.DeleteData(pages, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>For a row read from another store as it is.</summary>
    public ValueTask WriteRowAsync(string key, byte[] bytes, CancellationToken cancellationToken) => AddAsync(key, bytes, cancellationToken);

    public async ValueTask FlushAsync(CancellationToken cancellationToken)
    {
        if (_rows.Count == 0)
            return;

        if (!await cache.SetData(_rows, cancellationToken).ConfigureAwait(false))
            throw new IOException($"The {_rows.Count} corpus rows from '{_rows[0].Key}' on could not be saved.");

        _rows.Clear();
        _bytes = 0;
    }

    public static byte[] Serialize<T>(T value)
    {
        using var buffer = new MemoryStream();
        Serializer.Serialize(buffer, value);
        return buffer.ToArray();
    }

    private ValueTask AddAsync(string key, byte[] bytes, CancellationToken cancellationToken)
    {
        // A value with nothing set serializes to no bytes, and a missing row already reads as that value.
        if (bytes.Length == 0)
            return ValueTask.CompletedTask;

        _rows.Add((key, bytes));
        _bytes += bytes.Length;
        return _rows.Count >= RowsPerBatch || _bytes >= BytesPerBatch ? FlushAsync(cancellationToken) : ValueTask.CompletedTask;
    }
}
