using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Runtime.ExceptionServices;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>Reads files chosen together beside the corpus in use, one after another, each told the owner the ones
/// before it told. A file turned down is left out and leaves the others to be taken; what fails takes every file read
/// so far with it.</summary>
internal sealed class ChosenFilesReader(ExportCorpusInUse corpus, IFileImportFormat format)
{
    /// <param name="current">The corpus the files are read over; null at a sign-in.</param>
    /// <exception cref="NoFileTakenException">No file is taken; a file chosen alone throws why it was turned down.</exception>
    public async Task<ChosenFiles> ReadAsync(
        IChosenExportFiles files, FileImportAuthProvider chosen, ImportedCorpus? current, CancellationToken cancellationToken)
    {
        var read = new List<ChosenFileRead>(files.Names.Count);
        try
        {
            var owner = await ReadEachAsync(files, chosen, current, read, cancellationToken).ConfigureAwait(false);
            await ReadAgainAsync(files, chosen, current, owner, read, cancellationToken).ConfigureAwait(false);
            await LeaveOutRepeatedChatsAsync(files, read).ConfigureAwait(false);

            List<StagedExport> taken = [.. read.Select(file => file.Staged).OfType<StagedExport>()];
            List<FileImportLeftOut> leftOut = [.. read.Select(file => file.LeftOut).OfType<FileImportLeftOut>()];
            if (taken.Count == 0)
            {
                if (files.Names.Count == 1 && leftOut is [var only])
                    ExceptionDispatchInfo.Throw(only.Reason);

                throw new NoFileTakenException(leftOut);
            }

            return new ChosenFiles(taken, leftOut, owner);
        }
        catch
        {
            await corpus.DropAsync(read.Select(file => file.Staged).OfType<StagedExport>()).ConfigureAwait(false);
            throw;
        }
    }

    /// <returns>Whose the account is as the corpus and the files tell it.</returns>
    private async Task<CorpusOwner> ReadEachAsync(
        IChosenExportFiles files, FileImportAuthProvider chosen, ImportedCorpus? current, List<ChosenFileRead> read, CancellationToken cancellationToken)
    {
        var owner = ExportOwnerRules.OwnerOf(current);
        for (var index = 0; index < files.Names.Count; index++)
        {
            var file = await ReadFileAsync(files, index, chosen, current, owner, KnownChatsOf(current, read), cancellationToken).ConfigureAwait(false);
            read.Add(file);
            if (file.Staged is not { } staged)
                continue;

            if (ExportOwnerRules.AnotherAccountOf(owner.User, staged) is { } anotherAccount)
            {
                await corpus.DropAsync(staged).ConfigureAwait(false);
                read[^1] = file.LeftOutFor(files, anotherAccount);
            }
            else
            {
                owner = ExportOwnerRules.After(current, owner, staged);
            }
        }

        return owner;
    }

    // The order the files were chosen in changes nothing: a file is read again once a later one tells what it lacked. A
    // group read before any file told the owner wrote the owner's messages under an author of its own, and a second copy
    // of a chat's file read before the first went by the copy's name.
    private async Task ReadAgainAsync(
        IChosenExportFiles files, FileImportAuthProvider chosen, ImportedCorpus? current, CorpusOwner owner, List<ChosenFileRead> read,
        CancellationToken cancellationToken)
    {
        for (var at = 0; at < read.Count; at++)
        {
            if (read[at] is not { Staged: { } first } file)
                continue;

            var isOwnerToldLater = file.IsReadUnowned && owner.User is not null;
            if (!isOwnerToldLater && !read.Skip(at + 1).Any(later => IsOfAChatCopiedIn(first, later.Staged)))
                continue;

            await corpus.DropAsync(first).ConfigureAwait(false);
            read[at] = file with { Staged = null };
            var again = await ReadFileAsync(
                files, file.Index, chosen, current, owner, KnownChatsOf(current, read), cancellationToken).ConfigureAwait(false);
            read[at] = again;
            if (again.Staged is { } staged && ExportOwnerRules.AnotherAccountOf(owner.User, staged) is { } anotherAccount)
            {
                await corpus.DropAsync(staged).ConfigureAwait(false);
                read[at] = again.LeftOutFor(files, anotherAccount);
            }
        }
    }

    private bool IsOfAChatCopiedIn(StagedExport copy, StagedExport? later) =>
        later is not null && copy.CopyOfNameIds.Count > 0
        && KnownChatsOf(later).Any(chat => copy.CopyOfNameIds.Contains(chat.IdOfName, StringComparer.Ordinal));

    /// <param name="current">The corpus the file is read over; null at a sign-in.</param>
    private async Task<ChosenFileRead> ReadFileAsync(
        IChosenExportFiles files, int index, FileImportAuthProvider chosen, ImportedCorpus? current, CorpusOwner owner,
        IReadOnlyList<ExportKnownChat> knownChats, CancellationToken cancellationToken)
    {
        try
        {
            using var file = await files.SendAsync(index, cancellationToken).ConfigureAwait(false);
            var progress = chosen.Progress is { } sink ? new ReadProgressRelay(sink, file.Length) : null;
            var about = new ExportFile(
                file.Name, chosen.TimeZone, ExportOwnerRules.KnownOwnerOf(current, owner.User),
                IsKnownOwnerPicked: owner is { User: not null, Source: ExportOwnerSource.Picked })
            {
                KnownChats = knownChats,
            };
            var staged = await StageAsync(file.Content, about, progress, cancellationToken).ConfigureAwait(false);
            var isUnowned = about.KnownOwner is null && staged.Summary.Owner is null && staged.GroupAuthors.Count > 0;
            return new ChosenFileRead(index, staged, LeftOut: null, isUnowned);
        }
        catch (FileImportRejectedException rejection)
        {
            return new ChosenFileRead(index, Staged: null, FileImportLeftOut.Of(files, index, rejection), IsReadUnowned: false);
        }
    }

    private List<ExportKnownChat> KnownChatsOf(ImportedCorpus? current, IEnumerable<ChosenFileRead> read) =>
    [
        .. current is null ? [] : KnownChatsOf(current.Committed.Chats, current.Committed.Conversations),
        .. read.Select(file => file.Staged).OfType<StagedExport>().SelectMany(KnownChatsOf),
    ];

    private IEnumerable<ExportKnownChat> KnownChatsOf(StagedExport staged) => KnownChatsOf(staged.Chats, staged.Conversations);

    private IEnumerable<ExportKnownChat> KnownChatsOf(IReadOnlyList<ExportCorpusChat> chats, DtoUserConversations conversations) =>
        ExportCorpusEntry.Of(chats, conversations).Select(entry => new ExportKnownChat(entry.Chat.Kind, entry.Chat.Id, entry.Chat.NameId)
        {
            ReadMessagesAsync = cancellationToken => corpus.Store.ReadMessagesAsync(entry, cancellationToken),
        });

    // Of two files of one chat the later one is taken; the earlier is left out, so the user sees which. Two stretches of
    // a chat are both taken: the later is laid over the earlier within its own span, as it would be imported after it.
    private async Task LeaveOutRepeatedChatsAsync(IChosenExportFiles files, List<ChosenFileRead> read)
    {
        for (var at = 0; at < read.Count; at++)
        {
            if (read[at] is not { Staged: { } earlier } file
                || !read.Skip(at + 1).Any(later => later.Staged is { } staged && IsReplacedWholeBy(earlier, staged)))
                continue;

            await corpus.DropAsync(earlier).ConfigureAwait(false);
            read[at] = file.LeftOutFor(files, new FileImportRejectedException(
                FileImportRejection.SameChatLater, "A file chosen after this one holds the same chat."));
        }
    }

    private static bool IsReplacedWholeBy(StagedExport earlier, StagedExport later) =>
        earlier.Chats.Any(chat => later.Chats.Any(other =>
            other.Kind == chat.Kind && other.Id == chat.Id && !(chat.IsStretch && other.IsStretch)));

    private Task<StagedExport> StageAsync(
        Stream content, ExportFile about, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken) =>
        new ExportCorpusImporter(corpus.Store, (stream, sink, read, token) => ReadChatsAsync(stream, about, sink, read, token), corpus.Clock)
            .StageAsync(content, progress, cancellationToken);

    // A file with no chat the reader keeps is turned down with what it passed over.
    private async Task<ExportSummary> ReadChatsAsync(
        Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken)
    {
        var summary = await format.ReadAsync(stream, file, sink, progress, cancellationToken).ConfigureAwait(false);
        return summary.Conversations > 0
            ? summary
            : throw new FileImportRejectedException(FileImportRejection.NothingToImport, "The file holds no chats the app can analyze.")
            {
                Contents = format.Describe(summary),
            };
    }

    /// <param name="IsReadUnowned">Read before anything told the owner, of a group whose owner it could not tell.</param>
    private sealed record ChosenFileRead(int Index, StagedExport? Staged, FileImportLeftOut? LeftOut, bool IsReadUnowned)
    {
        public ChosenFileRead LeftOutFor(IChosenExportFiles files, FileImportRejectedException reason) =>
            new(Index, Staged: null, FileImportLeftOut.Of(files, Index, reason), IsReadUnowned: false);
    }

    private sealed class ReadProgressRelay(IProgress<FileImportProgress> sink, long? totalBytes) : IProgress<ExportReadProgress>
    {
        public void Report(ExportReadProgress value) => sink.Report(
            new FileImportProgress(value.BytesRead, totalBytes, value.Conversations, value.Messages, value.CurrentChatName));
    }
}

/// <param name="Taken">In the order they were chosen, staged beside the corpus.</param>
/// <param name="LeftOut">Files chosen together with them that are not taken.</param>
/// <param name="Owner">Whose the account is as the corpus and the files tell it.</param>
internal sealed record ChosenFiles(IReadOnlyList<StagedExport> Taken, IReadOnlyList<FileImportLeftOut> LeftOut, CorpusOwner Owner);
