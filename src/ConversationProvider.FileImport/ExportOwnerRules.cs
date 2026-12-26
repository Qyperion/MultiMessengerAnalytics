using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>Whose an import is as the corpus and the files read over it tell it, the same for every format.</summary>
internal static class ExportOwnerRules
{
    public static CorpusOwner OwnerOf(ImportedCorpus? corpus) =>
        corpus is null ? new CorpusOwner(null, ExportOwnerSource.Files) : new CorpusOwner(corpus.Meta.Owner, corpus.Meta.OwnerSource);

    /// <summary>The owner once <paramref name="file"/> is in: a corpus that stays without one stays so whatever a new
    /// file tells, and one that has none yet takes the file's.</summary>
    public static CorpusOwner After(ImportedCorpus? corpus, CorpusOwner kept, StagedExport file) =>
        corpus is { Meta.StaysWithoutOwner: true }
            ? kept
            : new CorpusOwner(
                OwnerAfter(kept.User, file.Summary, file.Summary.Owner),
                OwnerSourceAfter(kept.Source, kept.User, file.Summary, ExportOwnerSource.Files));

    /// <summary>The account section of a file names its owner in full; one told from a chat with one person, or picked
    /// among a group's authors, carries a display name alone and never replaces a fuller one.</summary>
    public static DtoUser? OwnerAfter(DtoUser? kept, ExportSummary file, DtoUser? fileOwner) =>
        file is { Owner: not null, IsOwnerDerived: false } ? fileOwner : kept ?? fileOwner;

    /// <summary>Where the owner <see cref="OwnerAfter"/> leaves came from: the file's when it is the file's owner.</summary>
    public static ExportOwnerSource OwnerSourceAfter(ExportOwnerSource keptSource, DtoUser? kept, ExportSummary file, ExportOwnerSource fileSource) =>
        file is { Owner: not null, IsOwnerDerived: false } || kept is null ? fileSource : keptSource;

    /// <summary>What a reader is told of the owner: <paramref name="owner"/>, or over a corpus that stays without one a
    /// user with no id; null until a file told it.</summary>
    public static DtoUser? KnownOwnerOf(ImportedCorpus? corpus, DtoUser? owner) =>
        corpus is { Meta.StaysWithoutOwner: true } ? owner ?? corpus.NoOwner : owner;

    public static FileImportRejectedException? AnotherAccountOf(DtoUser? owner, StagedExport staged) =>
        owner is { } known && staged.Summary.Owner is { } fileOwner && fileOwner.Id.Id != known.Id.Id
            ? new FileImportRejectedException(FileImportRejection.AnotherAccount, "The file is of another account.")
            {
                AccountName = fileOwner.FullName is { Length: > 0 } name ? name : fileOwner.Id.Id,
            }
            : null;

    /// <summary>Whom to ask about when no file tells the owner: those who appear in most groups first, for the account's
    /// own author is in every group of its export. Several files of one group mostly repeat its messages, so an author
    /// counts there as in the file that holds the most of theirs.</summary>
    public static IReadOnlyList<FileImportAuthor> AuthorsOf(IEnumerable<StagedExport> files) =>
    [
        .. files
            .SelectMany(file => file.GroupAuthors)
            .GroupBy(author => (author.UserId, author.GroupId))
            .Select(sameGroup => sameGroup.First() with { MessagesCount = sameGroup.Max(author => author.MessagesCount) })
            .GroupBy(author => author.UserId, StringComparer.Ordinal)
            .Select(same => new FileImportAuthor(same.Key, same.First().Name, same.Sum(author => author.MessagesCount), same.Count()))
            .OrderByDescending(author => author.ChatsCount)
            .ThenByDescending(author => author.MessagesCount)
            .ThenBy(author => author.UserId, StringComparer.Ordinal),
    ];

    // An author picked among files that call everyone by their own profile's name is named as the account is, as if a
    // file had told it.
    public static ExportOwnerSource SourceOfAnswer(IReadOnlyList<StagedExport> files, string? userId) =>
        userId is null ? ExportOwnerSource.Nobody
        : files
            .Where(file => file.GroupAuthors.Any(author => author.UserId == userId))
            .All(file => file.Summary.AuthorsGoByProfileNames)
            ? ExportOwnerSource.Files
            : ExportOwnerSource.Picked;

    // What the corpus keeps of such a file then names the owner as the file would have, which a later join goes by.
    public static IReadOnlyList<StagedExport> AsToldBy(IReadOnlyList<StagedExport> files, CorpusOwner owner) =>
        owner is { User: { } user, Source: ExportOwnerSource.Files }
            ?
            [
                .. files.Select(file => file.GroupAuthors.Any(author => author.UserId == user.Id.Id)
                    ? file with { Summary = file.Summary with { Owner = user, IsOwnerDerived = false } }
                    : file),
            ]
            : files;
}

/// <param name="User">Null when no author is the account's own, or none is told yet.</param>
internal readonly record struct CorpusOwner(DtoUser? User, ExportOwnerSource Source);
