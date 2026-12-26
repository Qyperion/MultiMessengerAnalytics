using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>A format's factory names its provider and makes one over a session's store; opening what the session keeps
/// and joining a repeat sign-in are the same for every format, apart from a format's own rule of whose two imports
/// are.</summary>
public abstract class FileImportProviderFactory : IDataProviderFactory, IProviderDataJoin
{
    public abstract string ProviderName { get; }

    protected abstract FileImportDataProvider Open(IConversationProviderCache cache);

    public async Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(sessionId))
            throw new ArgumentException("Invalid session id!", nameof(sessionId));

        var provider = Open(cache);
        await provider.LoadAsync(cancellationToken).ConfigureAwait(false);
        return provider;
    }

    public async Task<bool> IsSameAccountAsync(IConversationProviderCache signedIn, IConversationProviderCache earlier, CancellationToken cancellationToken = default) =>
        await ExportSessionJoin.OwnerOfAsync(signedIn, cancellationToken).ConfigureAwait(false) is { } joining
        && await ExportSessionJoin.OwnerOfAsync(earlier, cancellationToken).ConfigureAwait(false) is { } kept
        && IsSameAccount(joining, kept);

    /// <summary>An id is the messenger's own unless a format says otherwise, so the data is not even read.</summary>
    public virtual Task<AccountMatch> MatchOfSameIdAsync(
        IConversationProviderCache signedIn, IConversationProviderCache earlier, CancellationToken cancellationToken = default) =>
        Task.FromResult(AccountMatch.Same);

    // The provider is opened only to be asked its format's rule of a zone change: opening reads nothing.
    public Task<JoinedProviderData> JoinAsync(
        IConversationProviderCache from, IConversationProviderCache into, TimeZoneInfo timeZone, CancellationToken cancellationToken = default) =>
        ExportSessionJoin.JoinAsync(
            from, into, new ExportJoinRules(OwnerInto, Open(into).ZoneChange), timeZone, cancellationToken: cancellationToken);

    /// <summary>An export names its account by one id.</summary>
    protected virtual bool IsSameAccount(ImportedOwner signedIn, ImportedOwner earlier) => signedIn.User.Id.Id == earlier.User.Id.Id;

    /// <summary>The user the owner of a joining import becomes in the earlier session's data: the same one, unless a
    /// format knows one account by more than one id, and the joining rows then take the earlier owner's.</summary>
    protected virtual DtoUser OwnerInto(ImportedOwner joining, ImportedOwner earlier) => joining.User;
}
