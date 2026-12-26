using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Serilog;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>The steps of a sign-in from a file, and of an update from a new one, the same for every format.</summary>
/// <remarks>
/// A file is read beside the corpus in use. With no corpus yet — a sign-in — it is kept at once, after
/// <see cref="FileImportOwnerAuthProvider"/> when nothing tells whose it is; over a corpus, it waits for
/// <see cref="FileImportReviewAuthProvider"/> to come back applied, and it names an owner the corpus has not had yet only
/// when the user did not say that none of the authors is theirs.
/// Files chosen together (<see cref="FileImportAuthProvider.Files"/>) are read one after another, each told the owner
/// the ones before it told, and go the same way as one: one question, one review, one commit. A file of them that is
/// turned down leaves the others to be taken. A file sent alone is read as one chosen by itself.
/// </remarks>
internal sealed class FileImportSteps(ExportCorpusInUse corpus, IFileImportFormat format)
{
    private readonly ChosenFilesReader _reader = new(corpus, format);

    private readonly Lock _stagedLock = new();

    // Files read but not kept yet: those awaiting their owner or their review.
    private StagedFiles? _staged;

    public async Task<IAuthProvider?> NextAsync(IAuthProvider? currentProvider, CancellationToken cancellationToken)
    {
        switch (currentProvider)
        {
            case null:
                return new FileImportAuthProvider();

            case FileImportAuthProvider { Files: { } files } chosen:
                return await ReadChosenAsync(files, chosen, cancellationToken).ConfigureAwait(false);

            case FileImportAuthProvider { Content: { } content } file:
                return await ReadChosenAsync(new FileSentAlone(file, content), file, cancellationToken).ConfigureAwait(false);

            case FileImportAuthProvider:
                throw new InvalidOperationException("An export file is required to import it.");

            case FileImportOwnerAuthProvider choice:
                {
                    var staged = TakeStaged() ?? throw new InvalidOperationException("No export awaits its owner.");
                    var owner = new CorpusOwner(OwnerOf(staged, choice.OwnerUserId), ExportOwnerRules.SourceOfAnswer(staged.Files, choice.OwnerUserId));
                    StagedFiles settled;
                    try
                    {
                        settled = await SettleOwnerAsync(staged, owner.User, cancellationToken).ConfigureAwait(false);
                    }
                    catch
                    {
                        await corpus.DropAsync(staged.Files).ConfigureAwait(false);
                        throw;
                    }

                    return await KeepFirstAsync(settled with { Files = ExportOwnerRules.AsToldBy(settled.Files, owner) }, owner, cancellationToken)
                        .ConfigureAwait(false);
                }

            case FileImportReviewAuthProvider { Apply: true }:
                {
                    var staged = TakeStaged() ?? throw new InvalidOperationException("No export awaits its review.");
                    var current = corpus.Require();
                    var owner = staged.Files.Aggregate(ExportOwnerRules.OwnerOf(current), (kept, file) => ExportOwnerRules.After(current, kept, file));
                    var (meta, changes) = await corpus.CommitAsync(staged.Files, owner, cancellationToken).ConfigureAwait(false);
                    LogUnknowns(staged);
                    return new FileImportedAuthProvider(Summarize(meta.Summary, staged)) { Changes = changes };
                }

            case FileImportReviewAuthProvider:
                await DiscardStagedAsync().ConfigureAwait(false);
                return null;

            case FileImportedAuthProvider:
                corpus.Require();
                return null;

            default:
                throw new InvalidOperationException();
        }
    }

    private async Task<IAuthProvider> ReadChosenAsync(IChosenExportFiles files, FileImportAuthProvider chosen, CancellationToken cancellationToken)
    {
        // A page calls this in its own context, and bytes already here are read without ever giving it back: a click on
        // Cancel would wait for the end of the import.
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);

        await DiscardStagedAsync().ConfigureAwait(false);

        var current = corpus.Current;
        var read = await _reader.ReadAsync(files, chosen, current, cancellationToken).ConfigureAwait(false);
        StagedFiles? settled = null;
        try
        {
            var staging = new StagedFiles(read.Taken, read.LeftOut, ExportOwnerRules.AuthorsOf(read.Taken));

            // Only the authors of a group can be asked about: a channel has one author, and it is the channel.
            if (current is null && read.Owner.User is null && staging.Authors.Count > 0)
            {
                Stage(staging);
                return new FileImportOwnerAuthProvider(staging.Authors);
            }

            settled = await SettleOwnerAsync(staging, read.Owner.User, cancellationToken).ConfigureAwait(false);
            if (current is not null)
                return await ReviewAsync(current, settled, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await corpus.DropAsync(read.Taken).ConfigureAwait(false);
            if (settled is not null)
                await corpus.DropAsync(settled.Files).ConfigureAwait(false);

            throw;
        }

        // The commit drops the files' rows should it fail; once it is done, they are the corpus and nothing drops them.
        return await KeepFirstAsync(settled, read.Owner, cancellationToken).ConfigureAwait(false);
    }

    private async Task<FileImportReviewAuthProvider> ReviewAsync(ImportedCorpus current, StagedFiles staged, CancellationToken cancellationToken)
    {
        var preview = await ExportCorpusUpdate.PreviewAsync(corpus.Store, current.Committed, staged.Files, current.Meta.Owner, cancellationToken)
            .ConfigureAwait(false);
        var summary = Summarize(preview.Summary, staged) with
        {
            LatestMessageDate = preview.Changes.DataEndsAtUtc,
            GroupsMaybeKeptTwice = GroupsMaybeKeptTwice(current, staged),
        };
        Stage(staged);
        return new FileImportReviewAuthProvider(preview.Changes, summary);
    }

    // Only a name tells the group from before its upgrade, which is no proof: the user is told, and nothing is joined. The
    // export of the whole account leaves none of the chats kept before it.
    private static IReadOnlyList<string> GroupsMaybeKeptTwice(ImportedCorpus current, StagedFiles staged) =>
    [
        .. staged.Files
            .Where(file => file.Summary.IsSingleChat)
            .SelectMany(file => file.UpgradedGroups)
            .Where(upgraded => upgraded.Title.Length > 0 && current.Committed.Conversations.Chats.Any(kept =>
                kept.Id != upgraded.Id && string.Equals(kept.Title, upgraded.Title, StringComparison.Ordinal)))
            .Select(upgraded => upgraded.Title),
    ];

    /// <summary><see cref="SettleOwnerAsync(StagedExport, DtoUser?, CancellationToken)"/> of every file; one that
    /// fails takes the files settled before it with it, and leaves the rest as they were read.</summary>
    private async Task<StagedFiles> SettleOwnerAsync(StagedFiles staged, DtoUser? owner, CancellationToken cancellationToken)
    {
        var settled = new List<StagedExport>(staged.Files.Count);
        try
        {
            foreach (var file in staged.Files)
                settled.Add(await SettleOwnerAsync(file, owner, cancellationToken).ConfigureAwait(false));
        }
        catch
        {
            await corpus.DropAsync(settled.Where(file => !staged.Files.Contains(file))).ConfigureAwait(false);
            throw;
        }

        return staged with { Files = settled };
    }

    /// <summary>Puts <paramref name="owner"/> in place of the stand-in a file read before anything told the owner names
    /// the owner by (<see cref="ExportOwnerPlaceholder"/>), or takes the stand-in out when no author is the account's
    /// own: the chats that name it are written anew, and the file's rows read are dropped.</summary>
    /// <param name="owner">Null, or one with no id, when no author is the account's own.</param>
    private async Task<StagedExport> SettleOwnerAsync(StagedExport staged, DtoUser? owner, CancellationToken cancellationToken)
    {
        if (staged.OwnerPlaceholderChats.Count == 0)
            return staged;

        var swap = ExportOwnerSwap.OfPlaceholder(owner);
        var rewritten = await ExportChatRewrite.RewriteAsync(
            corpus.Store, corpus.Store, corpus.NewToken(), ExportCorpusPart.Of(staged),
            chat => new ExportChatChange(staged.OwnerPlaceholderChats.Contains((chat.Kind, chat.Id)) ? swap : null, Retiming: null),
            leavesUnchangedInPlace: false, cancellationToken).ConfigureAwait(false);
        var eventsLeftOut = MessagesOf(staged.Conversations) - MessagesOf(rewritten.Conversations);

        // An event left out is a line of the service, as the reader counts one of an owner it was told is no one.
        var summary = staged.Summary with
        {
            Messages = staged.Summary.Messages - eventsLeftOut,
            ServiceLines = staged.Summary.ServiceLines + eventsLeftOut,
        };

        await corpus.DropAsync(staged).ConfigureAwait(false);
        return rewritten with { Summary = summary, GroupAuthors = staged.GroupAuthors };
    }

    private static int MessagesOf(DtoUserConversations conversations) =>
        ExportCorpus.ConversationsOf(conversations).Sum(conversation => conversation.Source.MessagesCount ?? 0);

    private async Task<IAuthProvider> KeepFirstAsync(StagedFiles staged, CorpusOwner owner, CancellationToken cancellationToken)
    {
        var (meta, _) = await corpus.CommitAsync(staged.Files, owner, cancellationToken).ConfigureAwait(false);
        LogUnknowns(staged);
        return new FileImportedAuthProvider(Summarize(meta.Summary, staged));
    }

    private void LogUnknowns(StagedFiles staged)
    {
        if (ExportUnknowns.Of(staged.Files.Select(file => file.Summary)) is { } unknown)
            Log.Warning("{Source} applied with what its reader does not know: {Unknown}", format.SourceName, unknown);
    }

    // Which parts an export of several files holds, and which files chosen together were left out, is the same for
    // every format.
    private FileImportSummary Summarize(ExportSummary summary, StagedFiles staged) =>
        format.Describe(summary) with
        {
            MemberEvents = summary.MemberEvents,
            Parts = summary.Parts,
            JoinedChats = summary.JoinedChats,
            LeftOut = staged.LeftOut,
        };

    // The id stays the author's: the chats' rows are written under it before the user is asked.
    private static DtoUser? OwnerOf(StagedFiles staged, string? userId)
    {
        if (userId is null)
            return null;

        var author = staged.Authors.FirstOrDefault(candidate => candidate.UserId == userId)
            ?? throw new InvalidOperationException($"'{userId}' is none of the export's authors.");
        return ExportUsers.OfDisplayName(author.UserId, author.Name);
    }

    private void Stage(StagedFiles staged)
    {
        lock (_stagedLock)
            _staged = staged;
    }

    private StagedFiles? TakeStaged()
    {
        lock (_stagedLock)
        {
            var staged = _staged;
            _staged = null;
            return staged;
        }
    }

    private async Task DiscardStagedAsync()
    {
        if (TakeStaged() is { } staged)
            await corpus.DropAsync(staged.Files).ConfigureAwait(false);
    }

    /// <param name="Files">In the order they are laid over the corpus.</param>
    /// <param name="LeftOut">Files chosen together with them that are not taken.</param>
    /// <param name="Authors">Whom to ask about when no file tells the owner.</param>
    private sealed record StagedFiles(IReadOnlyList<StagedExport> Files, IReadOnlyList<FileImportLeftOut> LeftOut, IReadOnlyList<FileImportAuthor> Authors);

    // Its content is there to be read once, and so it is: a file is read again only once a later one tells the owner.
    private sealed class FileSentAlone(FileImportAuthProvider file, Stream content) : IChosenExportFiles
    {
        private int _isSent;

        public IReadOnlyList<string> Names { get; } = [file.FileName ?? string.Empty];

        public Task<ChosenExportFile> SendAsync(int index, CancellationToken cancellationToken) =>
            index == 0 && Interlocked.Exchange(ref _isSent, 1) == 0
                ? Task.FromResult(new ChosenExportFile(file.FileName, content, file.Length))
                : throw new InvalidOperationException("A file sent alone is read once.");
    }
}
