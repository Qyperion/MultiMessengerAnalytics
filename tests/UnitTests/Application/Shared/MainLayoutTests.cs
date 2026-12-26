using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Shared;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Shared;

public class MainLayoutTests
{
    private const string Session = "session-1";

    private static readonly UserSettings AtConnection = UserSettings.Default | UserSettings.SimpleView;

    [Fact]
    public async Task ALayoutBuiltAnew_KeepsWhatTheCircuitSaved_AndTheNextSaveKeepsItToo()
    {
        // Arrange
        await using var circuit = new Circuit();
        await circuit.BuildLayoutAsync(SignedIn(Session, AtConnection));
        await circuit.Preferences.SetSettingAsync(UserSettings.SimpleView, false);
        await circuit.StatisticsSettings.SaveDayStartHourAsync(0);

        // Act
        await circuit.BuildLayoutAsync(SignedIn(Session, AtConnection));
        var shown = (circuit.AppState.Settings, circuit.AppState.StatisticsSettings.DayStartHour);
        await circuit.Preferences.SetSettingAsync(UserSettings.ShowDebugTab, true);

        // Assert
        shown.Should().Be((UserSettings.Default.With(UserSettings.SimpleView, false), 0));
        var stored = UserPrincipal.FromClaims(circuit.Sessions.SavedClaims[Session]);
        stored.Settings.Should().Be(UserSettings.Default.With(UserSettings.SimpleView, false).With(UserSettings.ShowDebugTab, true));
        StatisticsSettings.Parse(stored.StatisticsSettingsJson).DayStartHour.Should().Be(0);
    }

    [Fact]
    public async Task AnotherSession_BringsItsOwnPreferences()
    {
        // Arrange
        await using var circuit = new Circuit();
        await circuit.BuildLayoutAsync(SignedIn(Session, AtConnection));

        // Act
        await circuit.BuildLayoutAsync(SignedIn("session-2", UserSettings.ShowDiagnostics));

        // Assert
        circuit.AppState.SessionId.Should().Be("session-2");
        circuit.AppState.UserPrincipal.SessionId.Should().Be("session-2");
        circuit.AppState.Settings.Should().Be(UserSettings.ShowDiagnostics);
    }

    private static UserPrincipal SignedIn(string sessionId, UserSettings settings) => UserPrincipal.FromClaims(
    [
        new Claim(ClaimTypes.Sid, sessionId),
        new Claim(CustomClaimTypes.DecryptionKey, "key"),
        new Claim(CustomClaimTypes.DataProvider, "Telegram"),
        new Claim(CustomClaimTypes.UserSettings, settings.ToClaimValue()),
    ]);

    private sealed class Circuit : IAsyncDisposable
    {
        private readonly ServiceProvider _services;
        private readonly HtmlRenderer _renderer;

        public Circuit()
        {
            _services = new ServiceCollection()
                .AddLogging()
                .AddSingleton(new DemoMode(false))
                .AddSingleton<NavigationManager>(new TestNavigationManager("http://localhost/dashboard"))
                .AddSingleton<IUserWrapper, UserWrapper>()
                .AddSingleton<IDataProviderLocator, OneProvider>()
                .AddSingleton<IWorkflowOrchestrator, RecordingOrchestrator>()
                .AddSingleton<IReadOnlyCollection<IConversationProviderInfo>>([])
                .AddSingleton<ISessionManager>(Sessions)
                .AddSingleton(AppState)
                .BuildServiceProvider();
            _renderer = new HtmlRenderer(_services, _services.GetRequiredService<ILoggerFactory>());
            Preferences = TestCircuit.ClaimsWriter(AppState, Sessions);
            StatisticsSettings = new StatisticsSettingsSaver(Preferences, AppState);
        }

        public ScopedAppState AppState { get; } = new();

        public RecordingSessionManager Sessions { get; } = new();

        public UserClaimsWriter Preferences { get; }

        public StatisticsSettingsSaver StatisticsSettings { get; }

        public Task BuildLayoutAsync(UserPrincipal atConnection) => _renderer.Dispatcher.InvokeAsync(() =>
            _renderer.RenderComponentAsync<CascadingValue<Task<AuthenticationState>>>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(CascadingValue<>.Value)] = Task.FromResult(new AuthenticationState(atConnection)),
                [nameof(CascadingValue<>.ChildContent)] = (RenderFragment)(builder =>
                {
                    builder.OpenComponent<BareLayout>(0);
                    builder.CloseComponent();
                }),
            })));

        public async ValueTask DisposeAsync()
        {
            await _renderer.DisposeAsync();
            await _services.DisposeAsync();
        }
    }

    // The layout without its frame, which needs a browser.
    private sealed class BareLayout : MainLayoutComponent
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
        }
    }

    private sealed class OneProvider : IDataProviderLocator
    {
        private readonly FakeDataProvider _provider = new();

        public Task<IDataProvider> Locate(
            string sessionId,
            string providerName,
            bool shouldBeAuthorized = true,
            ApiCredentials? ownApiCredentials = null,
            CancellationToken cancellationToken = default) => Task.FromResult<IDataProvider>(_provider);
    }
}
