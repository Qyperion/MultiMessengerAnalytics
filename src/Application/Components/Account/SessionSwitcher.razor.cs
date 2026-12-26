using AntDesign;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Serilog;

namespace MultiMessengerAnalytics.Application.Components.Account;

public class SessionSwitcherComponent : AppStateComponent
{
    protected const int TriggerAvatarPixels = 32;

    protected const int RowAvatarPixels = 28;

    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    [Inject]
    protected AccountSession AccountSession { get; set; } = default!;

    [Inject]
    protected IReadOnlyCollection<IConversationProviderInfo> ConversationProviderInfos { get; set; } = default!;

    /// <summary>A demo has one account and no way out of it: the switcher only names it.</summary>
    [Inject]
    protected DemoMode DemoMode { get; set; } = default!;

    [CascadingParameter]
    protected Task<AuthenticationState>? AuthStateTask { get; set; }

    protected SessionInfo? SignedInSession { get; private set; }
    protected IReadOnlyList<SessionInfo> OtherSessions { get; private set; } = [];
    protected AccountDeletionPrompt AccountDeletion { get; } = new();

    private string? _signedInSessionId;

    protected string SignedInLabel => SignedInSession is null
        ? "Sign in"
        : DescribeSession(SignedInSession);

    protected string SignedInName => SignedInSession is { } session ? DescribeSession(session) : string.Empty;

    /// <summary>The account's photo once this page has it, before that the one the session kept from its last visit.
    /// </summary>
    protected string? SignedInPhotoSrc => SignedInSession is { } session ? AppState.User?.Photo?.PhotoSrc ?? session.PhotoSrc : null;

    // The photo arrives after the first render.
    protected override StateTopic SubscribedTopics => StateTopic.Session;

    /// <summary>The signed-in session when it holds an import, which a newer file can update in place.</summary>
    protected SessionInfo? SignedInImport =>
        SignedInSession is { } session && ConversationProviderInfos.ImportsFile(session.ProviderName) ? session : null;

    protected bool IsUpdatingExport { get; set; }

    // The page's own sign-in names its session: the browser and the desktop app share the sessions, so another page
    // may have switched accounts or signed out since.
    protected override async Task OnInitializedAsync()
    {
        if (AuthStateTask is { } authStateTask)
            _signedInSessionId = ((await authStateTask).User as UserPrincipal)?.SessionId;

        ReloadSessions();
    }

    protected async Task SwitchTo(string sessionId)
    {
        if (string.IsNullOrEmpty(sessionId) || sessionId == SignedInSession?.SessionId)
            return;

        try
        {
            await AccountSession.SwitchToAsync(sessionId, await BrowserTimeZoneAsync());
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to switch to session {SessionId}", sessionId);
            await NotifyAsync("Could not switch account. Please try again.", NotificationType.Error);
        }
    }

    protected Task SignOut() => AccountSession.SignOutAsync();

    protected Task SignInWithAnotherAccount() => AccountSession.SignInWithAnotherAccountAsync();

    /// <summary>An import names where its messages end instead of its provider, on every page.</summary>
    protected string ProviderLabel(SessionInfo session) =>
        ConversationProviderInfos.ImportsFile(session.ProviderName)
            ? SavedAccount.ImportLabel(session, SavedAccount.HasNamesake(session, SignedInSession is { } signedIn ? [signedIn, .. OtherSessions] : OtherSessions))
            : session.ProviderName;

    protected void AskToDeleteAccount(SessionInfo session) =>
        AccountDeletion.Ask(session.SessionId, DescribeSession(session), session.ProviderName, ConversationProviderInfos);

    protected static string DescribeSession(SessionInfo session) => session.DisplayName;

    protected string? MessengerLogoOf(SessionInfo session) => SignInMessenger.LogoOf(ConversationProviderInfos, session.ProviderName);

    protected void ReloadSessions()
    {
        var sessions = SessionManager.ListSessions();
        SignedInSession = sessions.FirstOrDefault(s => s.SessionId == _signedInSessionId);
        // Another page's unfinished sign-in is a session too, but not an account to switch to; nor is one whose key is
        // lost, which only the sign-in page brings back.
        OtherSessions = sessions
            .Where(s => !s.IsPending && !s.IsKeyLost && s.SessionId != SignedInSession?.SessionId)
            .ToList();
    }
}
