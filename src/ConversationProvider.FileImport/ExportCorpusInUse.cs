using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>The corpus a session serves: the one each commit publishes.</summary>
internal sealed class ExportCorpusInUse(ExportCorpusStore store, TimeProvider clock, IFileImportFormat format)
{
    // Longer than reading any file and looking over its changes takes; until then rows nothing reads from may belong to
    // a file the other host is reading into the same session.
    internal static readonly TimeSpan AbandonedImportAge = TimeSpan.FromHours(1);

    private volatile ImportedCorpus? _current;

    public ExportCorpusStore Store => store;

    public TimeProvider Clock => clock;

    /// <summary>Null until an import of the current schema is in the store.</summary>
    public ImportedCorpus? Current => _current;

    public ImportedCorpus Require() => _current ?? throw new InvalidOperationException("No export has been imported for this session.");

    /// <summary>Reads what the session already keeps.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var corpus = await store.ReadCorpusAsync(cancellationToken).ConfigureAwait(false);

        // An import broken off by a closed app, and one read but never applied, leave rows nothing reads from.
        if (corpus is not null)
        {
            var abandonedBefore = clock.GetUtcNow() - AbandonedImportAge;
            await store.DeleteUnreferencedAsync(
                corpus.Meta,
                chat => ExportCorpusKeys.IssuedAt(chat.Token) is not { } issuedAt || issuedAt < abandonedBefore,
                cancellationToken).ConfigureAwait(false);
        }

        _current = corpus is null ? null : new ImportedCorpus(corpus, format.OwnerlessName);
    }

    public string NewToken() => ExportCorpusKeys.NewToken(clock.GetUtcNow());

    /// <summary>Makes <paramref name="files"/> part of the corpus in use; a commit that fails takes their rows with it.</summary>
    public async Task<(ExportCorpusMeta Meta, ConversationChanges Changes)> CommitAsync(
        IReadOnlyList<StagedExport> files, CorpusOwner owner, CancellationToken cancellationToken)
    {
        (ImportedCorpus Served, ConversationChanges Changes) applied;
        try
        {
            applied = await ExportCorpusUpdate
                .ApplyAsync(
                    store, isCorpusExpected: _current is not null, files, owner.User, owner.Source, clock.GetUtcNow().UtcDateTime,
                    corpus => new ImportedCorpus(corpus, format.OwnerlessName), cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            await DropAsync(files).ConfigureAwait(false);
            throw;
        }

        _current = applied.Served;
        return (applied.Served.Meta, applied.Changes);
    }

    public async Task DropAsync(IEnumerable<StagedExport> files)
    {
        foreach (var file in files)
            await DropAsync(file).ConfigureAwait(false);
    }

    public Task DropAsync(StagedExport staged) => store.DeleteImportAsync(staged.Token, CancellationToken.None);
}
