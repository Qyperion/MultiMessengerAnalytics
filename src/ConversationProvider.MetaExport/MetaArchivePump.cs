using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Collections.Frozen;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport;

/// <summary>Reads a ZIP archive of Meta's as it arrives, one chat in memory at a time, the media and every section the
/// reader does not take passed over unread. A chat's files are gathered while its folder lasts, and the chat is read
/// whole once another folder begins; each chat is written once.</summary>
/// <param name="paths">The folders of chats the reader knows.</param>
/// <param name="messageKeys">The keys of a message the reader knows; any other is reported as new.</param>
internal abstract class MetaArchivePump(
    ZipStreamReader archive, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, ArchivePaths paths, FrozenSet<string> messageKeys,
    MetaDiagnostics diagnostics)
{
    private readonly HashSet<(string Box, string Folder)> _startedThreads = [];
    private readonly HashSet<(ConversationKind Kind, string Id)> _conversationIds = [];

    private OpenThread? _thread;
    private int _chatFiles;
    private int _htmlChatFiles;

    protected ExportReadTally Tally { get; } = new(progress, () => archive.BytesRead);

    public async Task<ExportSummary> ReadAsync(CancellationToken cancellationToken)
    {
        while (await archive.ReadNextEntryAsync(cancellationToken).ConfigureAwait(false) is { } entry)
        {
            await TakeAsync(entry, cancellationToken).ConfigureAwait(false);
            Tally.ReportIfFarRead();
        }

        await CompleteThreadAsync(cancellationToken).ConfigureAwait(false);
        if (_chatFiles == 0)
            throw new MetaExportFormatException(_htmlChatFiles > 0 ? MetaExportFormatProblem.HtmlExport : MetaExportFormatProblem.NoChats);

        await archive.SkipToEndAsync(cancellationToken).ConfigureAwait(false);
        Tally.Report();
        return Tally.Summarize(Summary());
    }

    protected abstract ValueTask TakeAsync(ZipStreamEntry entry, CancellationToken cancellationToken);

    /// <summary>A chat of the regular export, its files put together.</summary>
    protected abstract ValueTask ReadThreadAsync(MetaThread thread, CancellationToken cancellationToken);

    /// <summary>The summary but for the chats and rows the tally counts.</summary>
    protected abstract ExportSummary Summary();

    /// <summary>A folder at the archive's root that holds the chats of Meta's other messenger.</summary>
    protected abstract bool IsOtherMessengersFolder(string? topFolder);

    /// <summary>A folder of chats the reader passes over unread, each of them counted as a request.</summary>
    protected abstract bool SkipsBox(string box);

    /// <exception cref="MetaExportFormatException">A chat of the other messenger.</exception>
    protected ArchiveEntryKind Classify(ZipStreamEntry entry, out ChatFile file)
    {
        var kind = paths.Classify(entry.Name, out file);
        if (kind != ArchiveEntryKind.Other && IsOtherMessengersFolder(ExportOrigins.TopFolderOf(entry.Name)))
            throw new MetaExportFormatException(MetaExportFormatProblem.OtherMessenger);

        return kind;
    }

    protected async ValueTask TakeChatFileAsync(ZipStreamEntry entry, ChatFile file, CancellationToken cancellationToken)
    {
        _chatFiles++;
        if (_thread is { } open && open.Key != file.Thread)
            await CompleteThreadAsync(cancellationToken).ConfigureAwait(false);

        if (_thread is null)
        {
            if (!_startedThreads.Add(file.Thread))
                throw new MetaExportFormatException(MetaExportFormatProblem.ChatSplitApart, file.Folder);

            var isSkipped = SkipsBox(file.Box);
            if (isSkipped)
                diagnostics.SkippedMessageRequests++;

            _thread = new OpenThread(file.Thread, isSkipped);
        }

        if (_thread.IsSkipped)
            return;

        try
        {
            var content = entry.OpenRead();
            await using var closing = content.ConfigureAwait(false);
            _thread.Parts.Add(await ThreadFile.ReadAsync(content, file.Part, messageKeys, diagnostics.UnknownKeys, cancellationToken).ConfigureAwait(false));
        }
        catch (JsonException ex)
        {
            throw new MetaExportFormatException(MetaExportFormatProblem.Damaged, file.Folder, ex);
        }
    }

    protected void TakeHtmlChatFile() => _htmlChatFiles++;

    /// <summary>A file of a chat that is no folder of the regular export: whole in itself.</summary>
    protected void NoteWholeChatFile() => _chatFiles++;

    /// <param name="name">What progress calls the chat.</param>
    /// <remarks>A second chat of the same id is counted instead.</remarks>
    protected async ValueTask WriteAsync(MetaChat chat, string name, CancellationToken cancellationToken)
    {
        if (!_conversationIds.Add((chat.Conversation.Kind, chat.Conversation.Id)))
        {
            diagnostics.SkippedUnknownChats++;
            return;
        }

        Tally.Begin(chat.Roles.Shape, name);

        await sink.BeginConversationAsync(chat.Conversation.Kind, chat.Conversation.Id, cancellationToken).ConfigureAwait(false);
        foreach (var message in chat.Messages)
        {
            await sink.MessageAsync(message, cancellationToken).ConfigureAwait(false);
            Tally.Message();
        }

        await sink.CompleteConversationAsync(chat.Conversation, cancellationToken).ConfigureAwait(false);
        Tally.End(chat.LastMessageDate);
    }

    private async ValueTask CompleteThreadAsync(CancellationToken cancellationToken)
    {
        var open = _thread;
        _thread = null;
        if (open is { IsSkipped: false, Parts.Count: > 0 })
            await ReadThreadAsync(new MetaThread(open.Key.Box, open.Key.Folder, open.Parts), cancellationToken).ConfigureAwait(false);
    }

    private sealed class OpenThread((string Box, string Folder) key, bool isSkipped)
    {
        public (string Box, string Folder) Key { get; } = key;

        public bool IsSkipped { get; } = isSkipped;

        public List<ThreadPart> Parts { get; } = [];
    }
}
