using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class UserClaimsWriterTests
{
    [Fact]
    public async Task SaveSettingsAsync_ReissuesTheCookie_WithTheCircuitFlags()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(CustomClaimTypes.UserSettings, "4"), new Claim(CustomClaimTypes.Timezone, "zone"));
        var jsInvoker = new RecordingJsInvoker();
        var writer = TestCircuit.ClaimsWriter(appState, js: jsInvoker);
        appState.Settings = UserSettings.EnableCaching | UserSettings.CollapsePeriodTimeline;

        // Act
        await writer.SaveSettingsAsync();

        // Assert
        jsInvoker.Cookies.Should().Equal((JwtAuthenticationOptions.CookieName, "new-jwt"));
        appState.UserPrincipal.FindAll(CustomClaimTypes.UserSettings).Select(claim => claim.Value)
            .Should().Equal(((uint)(UserSettings.EnableCaching | UserSettings.CollapsePeriodTimeline)).ToString());
        appState.UserPrincipal.FindFirst(CustomClaimTypes.Timezone)!.Value.Should().Be("zone");
    }

    [Fact]
    public async Task SetSettingAsync_FlipsOnlyThatFlag_AndSavesItIntoTheSignIn()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(CustomClaimTypes.UserSettings, "4"));
        var writer = TestCircuit.ClaimsWriter(appState);
        appState.Settings = UserSettings.EnableCaching | UserSettings.CollapsePeriodTimeline;

        // Act
        await writer.SetSettingAsync(UserSettings.CollapsePeriodTimeline, on: false);

        // Assert
        appState.Settings.Should().Be(UserSettings.EnableCaching);
        appState.UserPrincipal.FindFirst(CustomClaimTypes.UserSettings)!.Value.Should().Be(UserSettings.EnableCaching.ToClaimValue());
    }

    [Fact]
    public async Task SetSettingAsync_WhenTheWriteFails_PutsTheSettingsBack()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(CustomClaimTypes.UserSettings, "4"));
        var writer = TestCircuit.ClaimsWriter(appState, js: new RecordingJsInvoker { CookieFailure = new IOException("circuit gone") });
        appState.Settings = UserSettings.EnableCaching;

        // Act
        var write = () => writer.SetSettingAsync(UserSettings.ShowDebugTab, on: true);

        // Assert
        await write.Should().ThrowAsync<IOException>();
        appState.Settings.Should().Be(UserSettings.EnableCaching);
    }

    [Fact]
    public async Task ReplaceClaimAsync_WithoutAValue_RemovesTheClaim()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(CustomClaimTypes.RegionalFormat, "uk-UA"));
        var writer = TestCircuit.ClaimsWriter(appState);

        // Act
        await writer.ReplaceClaimAsync(CustomClaimTypes.RegionalFormat, null);

        // Assert
        appState.UserPrincipal.FindFirst(CustomClaimTypes.RegionalFormat).Should().BeNull();
    }

    [Fact]
    public async Task ReplaceClaimAsync_StoresTheReissuedJwt_WhereTheDesktopHostAuthenticatesFrom()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(CustomClaimTypes.UserSettings, "4"));
        var tokenStore = new RecordingAuthTokenStore();
        var writer = TestCircuit.ClaimsWriter(appState, tokens: tokenStore);

        // Act
        await writer.SaveSettingsAsync();

        // Assert
        tokenStore.Token.Should().Be("new-jwt");
    }

    [Fact]
    public async Task ReplaceClaimAsync_KeepsThePreferencesOnTheSessionRecord_ForTheNextResume()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(ClaimTypes.Sid, "s1"), new Claim(CustomClaimTypes.UserSettings, "4"));
        var sessionManager = new RecordingSessionManager();
        var writer = TestCircuit.ClaimsWriter(appState, sessionManager);

        // Act
        await writer.ReplaceClaimAsync(CustomClaimTypes.RegionalFormat, "uk-UA");

        // Assert
        sessionManager.SavedClaims["s1"].Select(claim => (claim.Type, claim.Value)).Should().BeEquivalentTo(
        [
            (ClaimTypes.Sid, "s1"),
            (CustomClaimTypes.UserSettings, "4"),
            (CustomClaimTypes.RegionalFormat, "uk-UA"),
        ]);
    }

    [Fact]
    public async Task ReplaceClaimsAsync_ReplacesAddsAndRemovesInOneJwt()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(
            new Claim(CustomClaimTypes.UserSettings, "4"),
            new Claim(CustomClaimTypes.RegionalFormat, "uk-UA"),
            new Claim(CustomClaimTypes.Timezone, "zone"));
        var jwtService = new FakeJwtService();
        var writer = TestCircuit.ClaimsWriter(appState, jwt: jwtService);

        // Act
        await writer.ReplaceClaimsAsync(new Dictionary<string, string?>
        {
            [CustomClaimTypes.UserSettings] = "8",
            [CustomClaimTypes.RegionalFormat] = null,
            [CustomClaimTypes.StatisticsSettings] = "{}",
        });

        // Assert
        jwtService.IssuedCount.Should().Be(1);
        appState.UserPrincipal.Claims.Select(claim => (claim.Type, claim.Value)).Should().BeEquivalentTo(
        [
            (CustomClaimTypes.UserSettings, "8"),
            (CustomClaimTypes.Timezone, "zone"),
            (CustomClaimTypes.StatisticsSettings, "{}"),
        ]);
    }

    [Fact]
    public async Task ReplaceClaimAsync_WhileAnotherWriteAwaitsTheBrowser_KeepsBothPreferences()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(ClaimTypes.Sid, "s1"), new Claim(CustomClaimTypes.UserSettings, "4"));
        var jwtService = new NumberingJwtService();
        var tokenStore = new GatedTokenStore();
        var sessionManager = new RecordingSessionManager();
        var writer = TestCircuit.ClaimsWriter(appState, sessionManager, jwtService, tokens: tokenStore);

        // Act
        var first = writer.ReplaceClaimAsync(CustomClaimTypes.UserSettings, "8");
        var second = writer.ReplaceClaimAsync(CustomClaimTypes.StatisticsSettings, "{}");
        tokenStore.FinishFirstWrite();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Assert
        (string, string)[] both = [(ClaimTypes.Sid, "s1"), (CustomClaimTypes.UserSettings, "8"), (CustomClaimTypes.StatisticsSettings, "{}")];
        jwtService.ClaimsOf(tokenStore.Stored[^1]).Should().BeEquivalentTo(both);
        Pairs(appState.UserPrincipal.Claims).Should().BeEquivalentTo(both);
        Pairs(sessionManager.SavedClaims["s1"]).Should().BeEquivalentTo(both);
    }

    [Fact]
    public async Task ReplaceClaimAsync_TwiceForOnePreference_KeepsTheLastValue()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(ClaimTypes.Sid, "s1"));
        var jwtService = new NumberingJwtService();
        var tokenStore = new GatedTokenStore();
        var sessionManager = new RecordingSessionManager();
        var writer = TestCircuit.ClaimsWriter(appState, sessionManager, jwtService, tokens: tokenStore);

        // Act
        var first = writer.ReplaceClaimAsync(CustomClaimTypes.RegionalFormat, "uk-UA");
        var second = writer.ReplaceClaimAsync(CustomClaimTypes.RegionalFormat, "en-GB");
        tokenStore.FinishFirstWrite();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Assert
        (string, string)[] last = [(ClaimTypes.Sid, "s1"), (CustomClaimTypes.RegionalFormat, "en-GB")];
        jwtService.ClaimsOf(tokenStore.Stored[^1]).Should().BeEquivalentTo(last);
        Pairs(appState.UserPrincipal.Claims).Should().BeEquivalentTo(last);
        Pairs(sessionManager.SavedClaims["s1"]).Should().BeEquivalentTo(last);
    }

    [Fact]
    public async Task ReplaceClaimAsync_AfterAWriteFailed_WritesTheNextOne()
    {
        // Arrange
        var appState = TestCircuit.SignedIn(new Claim(CustomClaimTypes.UserSettings, "4"));
        var tokenStore = new GatedTokenStore();
        var writer = TestCircuit.ClaimsWriter(appState, tokens: tokenStore);

        // Act
        var failed = writer.ReplaceClaimAsync(CustomClaimTypes.UserSettings, "8");
        var next = writer.ReplaceClaimAsync(CustomClaimTypes.StatisticsSettings, "{}");
        tokenStore.FailFirstWrite();
        var failing = () => failed;

        // Assert
        await failing.Should().ThrowAsync<IOException>();
        await next.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Pairs(appState.UserPrincipal.Claims).Should().BeEquivalentTo(
        [
            (CustomClaimTypes.UserSettings, "4"),
            (CustomClaimTypes.StatisticsSettings, "{}"),
        ]);
    }

    private static IEnumerable<(string Type, string Value)> Pairs(IEnumerable<Claim> claims) =>
        claims.Select(claim => (claim.Type, claim.Value));

    private sealed class NumberingJwtService : IJwtService
    {
        private readonly Dictionary<string, Claim[]> _issued = [];

        public IEnumerable<(string Type, string Value)> ClaimsOf(string jwt) => Pairs(_issued[jwt]);

        public JwtSecurityToken DecodeJwt(string jwtString) => throw new NotSupportedException();

        public string GenerateNewJwt(IEnumerable<Claim> claims)
        {
            var jwt = string.Create(CultureInfo.InvariantCulture, $"jwt-{_issued.Count + 1}");
            _issued[jwt] = [.. claims];
            return jwt;
        }
    }

    // The first write waits until the test finishes it, as the browser's does while the circuit takes other events.
    private sealed class GatedTokenStore : IAuthTokenStore
    {
        private readonly TaskCompletionSource _firstWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _writes;

        public List<string> Stored { get; } = [];

        public void FinishFirstWrite() => _firstWrite.SetResult();

        public void FailFirstWrite() => _firstWrite.SetException(new IOException("The browser went away."));

        public async Task StoreToken(string token)
        {
            if (++_writes == 1)
                await _firstWrite.Task;

            Stored.Add(token);
        }

        public Task ClearToken() => Task.CompletedTask;

        public Task<string?> GetToken() => Task.FromResult(Stored.LastOrDefault());
    }
}
