using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Settings;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

using Serilog;

using System.Globalization;
using System.Security.Claims;

namespace MultiMessengerAnalytics.Application.Services;

public sealed class SessionManager : ISessionManager
{
    // Telegram's login codes expire within minutes, so a sign-in this old waits for nothing.
    internal static readonly TimeSpan AbandonedSignInAge = TimeSpan.FromHours(1);

    private readonly ISessionStore _sessionStore;
    private readonly IDataProviderCacheService _dataProviderCacheService;
    private readonly IServiceScopeFactory _cacheScopeFactory;
    private readonly IJwtService _jwtService;
    private readonly IJwtSettings _jwtSettings;
    private readonly IUserWrapper _userWrapper;
    private readonly ISessionDiagnostics _diagnostics;
    private readonly SessionJoin _join;
    private readonly TimeProvider _clock;

    public SessionManager(
        ISessionStore sessionStore,
        IDataProviderCacheService dataProviderCacheService,
        IServiceScopeFactory cacheScopeFactory,
        IJwtService jwtService,
        IJwtSettings jwtSettings,
        IUserWrapper userWrapper,
        IReadOnlyCollection<IDataProviderFactory> providerFactories,
        ISessionDiagnostics diagnostics,
        TimeProvider? clock = null)
    {
        _sessionStore = sessionStore;
        _dataProviderCacheService = dataProviderCacheService;
        _cacheScopeFactory = cacheScopeFactory;
        _jwtService = jwtService;
        _jwtSettings = jwtSettings;
        _userWrapper = userWrapper;
        _diagnostics = diagnostics;
        _join = new SessionJoin(sessionStore, dataProviderCacheService, cacheScopeFactory, providerFactories);
        _clock = clock ?? TimeProvider.System;
    }

    private DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

    public IReadOnlyList<SessionInfo> ListSessions() => _sessionStore.List();

    public IReadOnlyList<SessionInfo> ListResumableSessions() => SelectResumable(_sessionStore.List());

    // One resume button per account: a failed join leaves an account two sessions, and the most recently used wins.
    internal static IReadOnlyList<SessionInfo> SelectResumable(IEnumerable<SessionInfo> sessions) =>
        sessions
            .Where(session => !session.IsPending)
            .OrderByDescending(session => session.LastUsedAt)
            .GroupBy(ResumeKeyOf)
            .Select(group => group.First())
            .ToList();

    private enum ResumeKeyKind { AccountId, NameAndNumber, Session }

    // The kind is part of the key, so an account id never matches a name or a session id that reads the same.
    private readonly record struct ResumeKey(string ProviderName, ResumeKeyKind Kind, string Key, string? Qualifier = null);

    // An account is known by its id, as a sign-in joins it, whatever it is named now, and one of two that share an id by
    // the key that tells it from the other; a record without an id by its name and number, so two accounts that share a
    // name stay apart. An import that counts no author as the user's belongs to no account, so it never shares a button
    // with another.
    private static ResumeKey ResumeKeyOf(SessionInfo session) =>
        session.AccountId is { Length: > 0 } accountId ? new(session.ProviderName, ResumeKeyKind.AccountId, accountId, session.NamesakeKey)
        : string.IsNullOrEmpty(session.Phone) ? new(session.ProviderName, ResumeKeyKind.Session, session.SessionId)
        : new(session.ProviderName, ResumeKeyKind.NameAndNumber, session.DisplayName, session.Phone);

    public async Task<SessionInfo> CreatePendingSession(string providerName)
    {
        if (string.IsNullOrWhiteSpace(providerName))
            throw new ArgumentException("Provider name must be provided", nameof(providerName));

        // Of any provider: an abandoned import keeps its whole archive in the cache until some sign-in clears it. A younger
        // pending sign-in stays: every tab and both hosts share the session store, and its page may still be waiting for
        // the code.
        var now = UtcNow;
        foreach (var stale in _sessionStore.List())
        {
            // LiteDB hands stored dates back in local time.
            if (stale.IsPending && stale.CreatedAt.ToUniversalTime() < now - AbandonedSignInAge)
                await DeleteSession(stale.SessionId).ConfigureAwait(true);
        }

        var session = new SessionInfo
        {
            SessionId = Guid.NewGuid().ToString(),
            ProviderName = providerName,
            DecryptionKey = NewDecryptionKey(),
            CreatedAt = now,
            LastUsedAt = now,
            IsPending = true,
        };
        _sessionStore.Upsert(session);
        return session;
    }

    public Task<string> ActivateSession(string sessionId, TimeZoneInfo timeZone)
    {
        var session = RequireSession(sessionId);
        if (session.IsKeyLost)
            throw new InvalidOperationException($"The key of session '{sessionId}' belongs to another Windows account or computer.");

        // Resume/switch ordering keys on LastUsedAt, so activation counts as usage.
        session.LastUsedAt = UtcNow;
        _sessionStore.Upsert(session);

        var claims = BuildClaims(session, timeZone);
        var jwt = _jwtService.GenerateNewJwt(claims);
        ApplyPrincipal(claims);
        return Task.FromResult(jwt);
    }

    public async Task<string> FinalizeLogin(string sessionId, DtoUser authedUser, TimeZoneInfo timeZone, DateTime? dataEndsAtUtc = null)
    {
        var session = RequireSession(sessionId);
        session.AccountName = BuildAccountName(authedUser);
        session.Phone = authedUser?.Phone ?? string.Empty;
        session.AccountId = AccountIdOf(authedUser);
        session.UserName = UserNameOf(authedUser);
        session.DataEndsAt = dataEndsAtUtc;
        session.IsPending = false;

        var (accountsEarlier, hasNamesake) = await _join.EarlierSessionOf(session).ConfigureAwait(true);
        session.NamesakeKey = hasNamesake ? session.SessionId : null;
        if (accountsEarlier is { } earlier)
        {
            // Should the join fail, the two stay one account all the same.
            session.NamesakeKey = earlier.NamesakeKey;
            if (earlier.IsKeyLost)
                await StartOverWithNewKey(earlier).ConfigureAwait(true);

            if (await TryJoin(session, earlier, timeZone).ConfigureAwait(true))
                return await ActivateSession(earlier.SessionId, timeZone).ConfigureAwait(false);
        }

        session.LastUsedAt = UtcNow;
        session.AwaitsFirstSetup = true;
        _sessionStore.Upsert(session);
        return await ActivateSession(sessionId, timeZone).ConfigureAwait(false);
    }

    // The account keeps its settings; what the lost key encrypted nothing can read any more.
    private async Task StartOverWithNewKey(SessionInfo session)
    {
        await ClearSessionScopedCacheAsync(session.SessionId).ConfigureAwait(false);
        session.DecryptionKey = NewDecryptionKey();
        session.IsKeyLost = false;
    }

    private static string NewDecryptionKey() => Guid.NewGuid().ToString();

    // A repeat sign-in moves into the account's earlier session, so its cache, summaries and settings stay with it.
    private async Task<bool> TryJoin(SessionInfo signedIn, SessionInfo earlier, TimeZoneInfo timeZone)
    {
        JoinedProviderData? joined;
        try
        {
            joined = await _join.MoveProviderState(signedIn, earlier, timeZone).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not move what the provider keeps for session {SessionId} into the account's earlier session {EarlierSessionId}; the two stay apart",
                signedIn.SessionId, earlier.SessionId);
            return false;
        }

        // The account is as the joined data tells it, which may name it otherwise than the sign-in's own file did. A
        // file that only tells its owner's display name signs in without a number; the earlier one stays.
        var account = joined?.Owner;
        earlier.AccountName = (account is null ? signedIn.AccountName : BuildAccountName(account)) is { Length: > 0 } name ? name : earlier.AccountName;
        earlier.Phone = (account is null ? signedIn.Phone : account.Phone) is { Length: > 0 } phone ? phone : earlier.Phone;
        earlier.AccountId = account is null ? signedIn.AccountId : AccountIdOf(account) ?? earlier.AccountId;
        earlier.UserName = account is null ? signedIn.UserName : UserNameOf(account) ?? earlier.UserName;
        earlier.DataEndsAt = joined is null ? signedIn.DataEndsAt : joined.Changes.DataEndsAtUtc;
        _sessionStore.Upsert(earlier);
        await DeleteSession(signedIn.SessionId).ConfigureAwait(true);

        if (joined is not null)
            await _join.ForgetRemovedConversations(earlier, joined.Changes).ConfigureAwait(true);

        return true;
    }

    public SessionInfo? GetSession(string sessionId) => _sessionStore.Get(sessionId);

    public void SavePreferences(string sessionId, IEnumerable<Claim> claims)
    {
        if (_sessionStore.Get(sessionId) is not { } session)
            return;

        session.Preferences = claims
            .Where(claim => CustomClaimTypes.Preferences.Contains(claim.Type))
            .ToDictionary(claim => claim.Type, claim => claim.Value);
        _sessionStore.Upsert(session);
    }

    public void CompleteFirstSetup(string sessionId)
    {
        if (_sessionStore.Get(sessionId) is not { } session)
            return;

        session.AwaitsFirstSetup = false;
        _sessionStore.Upsert(session);
    }

    public void SaveImport(string sessionId, DtoUser owner, DateTime? dataEndsAtUtc)
    {
        if (_sessionStore.Get(sessionId) is not { } session)
            return;

        session.DataEndsAt = dataEndsAtUtc;
        session.AccountName = BuildAccountName(owner) is { Length: > 0 } name ? name : session.AccountName;
        session.Phone = owner.Phone is { Length: > 0 } phone ? phone : session.Phone;
        session.UserName = UserNameOf(owner) ?? session.UserName;

        // A session no file had told the owner of takes the account of the first file that does; one's account stays.
        session.AccountId ??= AccountIdOf(owner);
        _sessionStore.Upsert(session);
    }

    public async Task DeleteSession(string sessionId)
    {
        if (string.IsNullOrEmpty(sessionId))
            return;

        // A sign-in that never ended names no chat, and its calls in the log tell why it did not.
        var neverSignedIn = _sessionStore.Get(sessionId) is { IsPending: true };

        // This host's provider writes its sign-in once more as it closes; the other host's writes nothing once the
        // record is gone (SessionBoundProviderCache), so the purge comes last.
        _dataProviderCacheService.RemoveDataProvider(sessionId);
        _sessionStore.Remove(sessionId);
        await ClearSessionScopedCacheAsync(sessionId).ConfigureAwait(false);
        if (!neverSignedIn)
            _diagnostics.ClearOfSession(sessionId);
    }

    private SessionInfo RequireSession(string sessionId)
    {
        var session = _sessionStore.Get(sessionId);
        if (session is null)
            throw new InvalidOperationException($"Session '{sessionId}' not found.");
        return session;
    }

    private IReadOnlyCollection<Claim> BuildClaims(SessionInfo session, TimeZoneInfo timeZone)
    {
        var preferences = new Dictionary<string, string>(session.Preferences)
        {
            [CustomClaimTypes.UserSettings] = session.Preferences.GetValueOrDefault(CustomClaimTypes.UserSettings)
                ?? UserSettings.Default.ToClaimValue(),
            [CustomClaimTypes.Timezone] = session.Preferences.GetValueOrDefault(CustomClaimTypes.Timezone)
                ?? TimeZoneClaim.ValueOf(timeZone),
        };

        var claims = new List<Claim>
        {
            new(ClaimTypes.Version, _jwtSettings.Version.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Sid, session.SessionId),
            new(CustomClaimTypes.DecryptionKey, session.DecryptionKey),
            new(CustomClaimTypes.DataProvider, session.ProviderName ?? string.Empty),
        };
        claims.AddRange(preferences.Select(preference => new Claim(preference.Key, preference.Value)));

        if (!string.IsNullOrEmpty(session.AccountName))
            claims.Add(new Claim(ClaimTypes.Name, session.AccountName));
        if (!string.IsNullOrEmpty(session.Phone))
            claims.Add(new Claim(ClaimTypes.MobilePhone, session.Phone));

        return claims;
    }

    private void ApplyPrincipal(IEnumerable<Claim> claims)
    {
        _userWrapper.User = UserPrincipal.FromClaims(claims);
    }

    private async Task ClearSessionScopedCacheAsync(string sessionId)
    {
        var sessionCache = SessionScopedCacheService.Create(_cacheScopeFactory, _userWrapper.User, sessionId);

        // Every store, unlike the Settings page purge: the persisted summaries are encrypted with this session's key
        // and become undecryptable garbage once it is gone.
        foreach (var storeName in CacheConstants.AllStoreNames)
        {
            try
            {
                await sessionCache.ClearAll(storeName).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to purge session-scoped cache rows for store '{StoreName}' (session {SessionId})", storeName, sessionId);
            }
        }
    }

    // Trimmed, unlike FullName: a name of spaces alone names no one, and the phone stands for the account instead.
    private static string BuildAccountName(DtoUser? user) => user is null
        ? string.Empty
        : PersonName.Join(user.FirstName?.Trim(), user.LastName?.Trim()) is { Length: > 0 } name ? name : user.Phone;

    private static string? AccountIdOf(DtoUser? user) => user?.Id?.Id is { Length: > 0 } id ? id : null;

    private static string? UserNameOf(DtoUser? user) => user?.UserName is { Length: > 0 } userName ? userName : null;
}
