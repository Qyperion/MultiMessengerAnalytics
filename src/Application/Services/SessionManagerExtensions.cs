using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Security.Claims;

namespace MultiMessengerAnalytics.Application.Services;

public static class SessionManagerExtensions
{
    extension(ISessionManager sessions)
    {
        /// <summary>Judged by the page's own session, never another page's or host's unfinished one.</summary>
        public bool IsSignInUnfinished(ClaimsPrincipal? user) =>
            (user as UserPrincipal)?.SessionId is { } sessionId && sessions.GetSession(sessionId)?.IsPending == true;

        public bool IsSignedIn(ClaimsPrincipal? user) =>
            user?.Identity?.IsAuthenticated == true && !sessions.IsSignInUnfinished(user);
    }
}
