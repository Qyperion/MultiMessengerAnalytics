using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Hosting.Services;

/// <summary>A circuit with no page: what the layout of the pages does once a user is signed in, for the code that
/// prepares a demo.</summary>
public static class DemoCircuit
{
    /// <param name="circuit">A scope of its own, as a browser tab has, with someone signed in.</param>
    public static ScopedAppState Open(IServiceProvider circuit, IDataProvider provider)
    {
        var principal = circuit.GetRequiredService<IUserWrapper>().User ?? throw new InvalidOperationException("No one is signed in.");
        var appState = circuit.GetRequiredService<ScopedAppState>();
        appState.UserPrincipal = principal;
        appState.Settings = principal.Settings;
        appState.StatisticsSettings = StatisticsSettings.Parse(principal.StatisticsSettingsJson);
        appState.SessionId = principal.SessionId!;
        appState.Services.DataProvider = provider;
        appState.Services.DataEndsAtUtc = circuit.GetRequiredService<ISessionManager>().GetSession(appState.SessionId)?.DataEndsAt;
        appState.Services.CacheService = SessionScopedCacheService.Create(
            circuit.GetRequiredService<IServiceScopeFactory>(), principal, appState.SessionId);
        return appState;
    }
}
