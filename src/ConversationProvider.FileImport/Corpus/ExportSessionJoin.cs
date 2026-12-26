using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>A repeat sign-in of an account that already has a session: the corpus it imported is brought into the
/// earlier one by the same rule as a new file within it.</summary>
internal static class ExportSessionJoin
{
    /// <summary>The owner of what a session imported; null when no author is the account's own, or the session keeps
    /// no corpus of the current schema.</summary>
    public static async Task<ImportedOwner?> OwnerOfAsync(IConversationProviderCache cache, CancellationToken cancellationToken)
    {
        var meta = await new ExportCorpusStore(cache).ReadMetaAsync(cancellationToken).ConfigureAwait(false);
        return meta is { SchemaVersion: ExportCorpusMeta.CurrentSchemaVersion } ? ExportOwnerSwap.ImportedOwnerOf(meta) : null;
    }

    /// <summary>An export of several files comes part by part, each as its file would, in one commit.</summary>
    /// <param name="rules">The format's own part; by default the joining owner stays as it is and times stay as read.</param>
    /// <param name="timeZone">The zone the earlier session shows time in, which a chat read in another is read in anew,
    /// where its format reads times in a zone.</param>
    public static async Task<JoinedProviderData> JoinAsync(
        IConversationProviderCache from, IConversationProviderCache into, ExportJoinRules? rules = null, TimeZoneInfo? timeZone = null,
        TimeProvider? clock = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(into);

        rules ??= ExportJoinRules.Default;
        var source = new ExportCorpusStore(from);
        var target = new ExportCorpusStore(into);
        var joining = await source.ReadCorpusAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The signing-in session has no imported export to join with.");
        var earlier = await target.ReadMetaAsync(cancellationToken).ConfigureAwait(false);
        var swap = ExportOwnerSwap.Of(joining.Meta, earlier, rules.OwnerInto);
        var files = joining.Files;
        var now = (clock ?? TimeProvider.System).GetUtcNow();
        var joiningSummary = swap?.ApplyTo(joining.Meta.Summary) ?? joining.Meta.Summary;
        var owner = ExportOwnerRules.OwnerAfter(earlier?.Owner, joiningSummary, swap?.To ?? joining.Meta.Owner);
        var ownerSource = ExportOwnerRules.OwnerSourceAfter(
            earlier?.OwnerSource ?? ExportOwnerSource.Files, earlier?.Owner, joiningSummary, joining.Meta.OwnerSource);
        var staged = new List<StagedExport>(files.Count);
        var tokens = new List<string>(files.Count);
        ConversationChanges changes;
        try
        {
            foreach (var file in files)
            {
                var token = ExportCorpusKeys.NewToken(now);
                tokens.Add(token);
                staged.Add(await CopyFileAsync(source, target, token, file, swap, chat => ExportRetiming.Of(chat, rules.ZoneChange, timeZone), cancellationToken)
                    .ConfigureAwait(false));
            }

            (_, changes) = await ExportCorpusUpdate
                .ApplyAsync(
                    target, isCorpusExpected: earlier is { SchemaVersion: ExportCorpusMeta.CurrentSchemaVersion }, staged, owner, ownerSource,
                    now.UtcDateTime, cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            // Nothing was committed: the copied rows belong to no corpus.
            foreach (var token in tokens)
                await target.DeleteImportAsync(token, CancellationToken.None).ConfigureAwait(false);

            throw;
        }

        return new JoinedProviderData(changes, owner);
    }

    // A file nothing changes is copied row for row, its list of chats as it is.
    private static async Task<StagedExport> CopyFileAsync(
        ExportCorpusStore source, ExportCorpusStore target, string token, ExportCorpusPart file, ExportOwnerSwap? swap,
        Func<ExportCorpusChat, ExportRetiming?> retimingOf, CancellationToken cancellationToken)
    {
        if (swap is null && file.Chats.All(chat => retimingOf(chat) is null))
        {
            await source.CopyChatRowsAsync(ExportCorpusEntry.Every(file.Chats, file.Conversations), target.OpenWriter(token), cancellationToken)
                .ConfigureAwait(false);
            return new StagedExport(token, file.Summary, file.Conversations, [.. file.Chats.Select(chat => chat with { Token = token })], GroupAuthors: []);
        }

        var copied = await ExportChatRewrite.RewriteAsync(
            source, target, token, file, chat => new ExportChatChange(swap, retimingOf(chat)), leavesUnchangedInPlace: false, cancellationToken)
            .ConfigureAwait(false);
        return copied with { Summary = swap?.ApplyTo(file.Summary) ?? file.Summary };
    }
}
