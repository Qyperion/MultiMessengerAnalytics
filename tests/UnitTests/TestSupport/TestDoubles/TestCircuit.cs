using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

using System.Reflection;
using System.Security.Claims;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal static class TestCircuit
{
    private static readonly PropertyInfo InjectedAppState =
        typeof(AppStateComponent).GetProperty("AppState", BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>Gives a component the test builds without a renderer the circuit DI would inject.</summary>
    public static TComponent Inject<TComponent>(TComponent component, ScopedAppState? appState = null)
        where TComponent : AppStateComponent
    {
        InjectedAppState.SetValue(component, appState ?? new ScopedAppState());
        return component;
    }

    public static ScopedAppState SignedIn(params Claim[] claims) => new()
    {
        UserPrincipal = new UserPrincipal(new ClaimsIdentity(claims, JwtAuthenticationOptions.AuthenticationScheme)),
    };

    public static UserClaimsWriter ClaimsWriter(
        ScopedAppState appState,
        ISessionManager? sessions = null,
        IJwtService? jwt = null,
        IJSInvoker? js = null,
        IAuthTokenStore? tokens = null) => new(
        jwt ?? new FakeJwtService(),
        new SignInToken(js ?? new RecordingJsInvoker(), tokens ?? new NullAuthTokenStore()),
        sessions ?? new RecordingSessionManager(),
        appState);
}
