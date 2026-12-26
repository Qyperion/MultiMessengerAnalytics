using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>What a session's imported data tells of whose account it is.</summary>
/// <param name="Owner">Null when no author is the account's own.</param>
/// <param name="ChatsByPart">By the number of the part of an export of several files; a whole export is part 0.</param>
public sealed record ImportedAccount(DtoUser? Owner, IReadOnlyDictionary<int, IReadOnlySet<(ConversationKind Kind, string Id)>> ChatsByPart)
{
    /// <returns><see langword="null"/> when the session keeps no import of the current schema.</returns>
    public static async Task<ImportedAccount?> OfAsync(IConversationProviderCache cache, CancellationToken cancellationToken = default)
    {
        if (await new ExportCorpusStore(cache).ReadCorpusAsync(cancellationToken).ConfigureAwait(false) is not { } corpus)
            return null;

        return new ImportedAccount(
            corpus.Meta.Owner,
            corpus.Files.ToDictionary(
                file => file.Number,
                file => (IReadOnlySet<(ConversationKind Kind, string Id)>)file.Chats.Select(chat => (chat.Kind, chat.Id)).ToHashSet()));
    }
}
