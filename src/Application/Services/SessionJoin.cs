using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

using System.Security.Claims;

namespace MultiMessengerAnalytics.Application.Services;

// A repeat sign-in moves into the account's earlier session, so its cache, summaries and settings stay with it: this
// finds that session and moves what the provider keeps; the session records stay with SessionManager.
internal sealed class SessionJoin(
    ISessionStore sessionStore,
    IDataProviderCacheService dataProviderCacheService,
    IServiceScopeFactory cacheScopeFactory,
    IReadOnlyCollection<IDataProviderFactory> providerFactories)
{
    private readonly IReadOnlyDictionary<string, IProviderDataJoin> _dataJoins = providerFactories
        .Where(factory => factory is IProviderDataJoin)
        .GroupBy(factory => factory.ProviderName, StringComparer.Ordinal)
        .ToDictionary(group => group.Key, group => (IProviderDataJoin)group.First(), StringComparer.Ordinal);

    // The most recently used session of the account, by its id or by the provider's rule. Of sessions of one id the
    // provider may tell some to be another account's; one it cannot tell of gives way to one it knows to be this account's.
    public async Task<EarlierSession> EarlierSessionOf(SessionInfo signedIn)
    {
        if (signedIn.AccountId is not { Length: > 0 } accountId)
            return default;

        var join = _dataJoins.GetValueOrDefault(signedIn.ProviderName);
        var candidates = sessionStore.List()
            .Where(other => other.SessionId != signedIn.SessionId && !other.IsPending
                && string.Equals(signedIn.ProviderName, other.ProviderName, StringComparison.Ordinal))
            .OrderByDescending(other => other.LastUsedAt);
        SessionInfo? possible = null;
        var hasNamesake = false;
        foreach (var other in candidates)
        {
            var hasSameId = string.Equals(accountId, other.AccountId, StringComparison.Ordinal);
            var match = hasSameId
                ? await MatchOfSameId(join, signedIn, other).ConfigureAwait(true)
                : await MatchOfAnotherId(join, signedIn, other).ConfigureAwait(true);
            switch (match)
            {
                case AccountMatch.Same:
                    return new EarlierSession(other, hasNamesake);
                case AccountMatch.Unknown:
                    possible ??= other;
                    break;
                case AccountMatch.Different:
                    hasNamesake |= hasSameId;
                    break;
            }
        }

        return new EarlierSession(possible, hasNamesake);
    }

    private async Task<AccountMatch> MatchOfSameId(IProviderDataJoin? join, SessionInfo signedIn, SessionInfo other)
    {
        if (join is null)
            return AccountMatch.Same;

        // Nothing it keeps can be read any more, so nothing is lost by the move either.
        if (other.IsKeyLost)
            return AccountMatch.Unknown;

        try
        {
            return await join.MatchOfSameIdAsync(new ConversationProviderCache(SessionCache(signedIn)), new ConversationProviderCache(SessionCache(other)))
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // A move replaces what the earlier session keeps, so a mistake must leave the two apart.
            Log.Warning(ex, "Could not tell whether session {SessionId} is of the account of session {OtherSessionId}, which has the same id; the two stay apart",
                signedIn.SessionId, other.SessionId);
            return AccountMatch.Different;
        }
    }

    private async Task<AccountMatch> MatchOfAnotherId(IProviderDataJoin? join, SessionInfo signedIn, SessionInfo other)
    {
        if (join is null)
            return AccountMatch.Different;

        try
        {
            return await join.IsSameAccountAsync(new ConversationProviderCache(SessionCache(signedIn)), new ConversationProviderCache(SessionCache(other)))
                .ConfigureAwait(false) ? AccountMatch.Same : AccountMatch.Different;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not tell whether session {SessionId} is of the account of session {OtherSessionId}", signedIn.SessionId, other.SessionId);
            return AccountMatch.Different;
        }
    }

    /// <param name="timeZone">The sign-in page's, which the earlier session's own setting overrides.</param>
    /// <returns>What the move did to the earlier session's conversations and whose its data is; null when only a sign-in
    /// moved.</returns>
    public async Task<JoinedProviderData?> MoveProviderState(SessionInfo signedIn, SessionInfo earlier, TimeZoneInfo timeZone)
    {
        // A provider writes its sign-in once more as it closes, so both close before the move, not over it.
        dataProviderCacheService.RemoveDataProvider(signedIn.SessionId);
        dataProviderCacheService.RemoveDataProvider(earlier.SessionId);
        var shownIn = TimeZoneClaim.Parse(earlier.Preferences.GetValueOrDefault(CustomClaimTypes.Timezone)) ?? timeZone;
        return await Move(signedIn, earlier, shownIn).ConfigureAwait(true);
    }

    // The join already stands; a summary left behind only shows a chat that is gone.
    public async Task ForgetRemovedConversations(SessionInfo session, ConversationChanges changes)
    {
        try
        {
            await RemovedConversations.ForgetAsync(SessionCache(session), changes).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not drop the summaries of the chats the new import of session {SessionId} no longer holds", session.SessionId);
        }
    }

    // A provider keeps a sign-in, imported data, or both; a session with neither has nothing to join with.
    private async Task<JoinedProviderData?> Move(SessionInfo from, SessionInfo to, TimeZoneInfo timeZone)
    {
        var source = SessionCache(from);
        var target = SessionCache(to);

        var signIn = await ReadSignIn(source, from).ConfigureAwait(false);
        var dataIds = await source.GetIds(string.Empty, CacheConstants.ProviderCorpusStoreName).ConfigureAwait(false);
        if (signIn.Count == 0 && dataIds.Count == 0)
            throw new InvalidOperationException($"Session {from.SessionId} has neither a sign-in nor imported data to move.");

        JoinedProviderData? joined = null;
        if (dataIds.Count > 0)
        {
            if (!_dataJoins.TryGetValue(from.ProviderName, out var join))
                throw new InvalidOperationException($"{from.ProviderName} has no rule to join the imported data of session {from.SessionId} by.");

            joined = await join.JoinAsync(new ConversationProviderCache(source), new ConversationProviderCache(target), timeZone).ConfigureAwait(false);
        }

        // The auth store holds a provider's whole sign-in, so it moves whole, re-encrypted with the target session's
        // key, and in one step: a move that fails leaves the target its own sign-in.
        if (signIn.Count > 0 && !await target.ReplaceRaw(string.Empty, signIn, CacheConstants.AuthStoreName).ConfigureAwait(false))
            throw new InvalidOperationException($"The sign-in of session {from.SessionId} could not be saved to session {to.SessionId}.");

        return joined;
    }

    private static async Task<List<(string Id, byte[] Data)>> ReadSignIn(ICacheService source, SessionInfo from)
    {
        var rows = new List<(string Id, byte[] Data)>();
        foreach (var (id, _) in await source.GetEntrySizes(string.Empty, CacheConstants.AuthStoreName).ConfigureAwait(false))
        {
            var data = await source.GetRaw(id, CacheConstants.AuthStoreName).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"The sign-in row '{id}' of session {from.SessionId} cannot be read.");
            rows.Add((id, data));
        }

        return rows;
    }

    // The cache derives its AES key from the principal's decryption key, so each side of a move needs its own.
    private SessionScopedCacheService SessionCache(SessionInfo session)
    {
        var principal = UserPrincipal.FromClaims(
        [
            new Claim(ClaimTypes.Sid, session.SessionId),
            new Claim(CustomClaimTypes.DecryptionKey, session.DecryptionKey),
        ]);
        return SessionScopedCacheService.Create(cacheScopeFactory, principal, session.SessionId);
    }
}

/// <param name="Session">Null when the account has none.</param>
/// <param name="HasNamesake">Another account's session has the account's id.</param>
internal readonly record struct EarlierSession(SessionInfo? Session, bool HasNamesake);
