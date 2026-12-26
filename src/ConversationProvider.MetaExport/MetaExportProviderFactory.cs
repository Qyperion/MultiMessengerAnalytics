using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport;

/// <summary>An owner's id is made from their name, so two accounts of one name have one id: what else the two imports
/// hold tells them apart.</summary>
public abstract class MetaExportProviderFactory : FileImportProviderFactory
{
    public sealed override async Task<AccountMatch> MatchOfSameIdAsync(
        IConversationProviderCache signedIn, IConversationProviderCache earlier, CancellationToken cancellationToken = default) =>
        await ImportedAccount.OfAsync(signedIn, cancellationToken).ConfigureAwait(false) is { } joining
        && await ImportedAccount.OfAsync(earlier, cancellationToken).ConfigureAwait(false) is { } kept
            ? MetaAccounts.MatchOf(joining, kept)
            : AccountMatch.Unknown;
}
