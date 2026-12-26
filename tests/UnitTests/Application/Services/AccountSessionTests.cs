using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class AccountSessionTests
{
    [Fact]
    public async Task SwitchToAsync_StoresTheSessionsSignInAndOpensTheDashboard()
    {
        // Arrange
        var jsInvoker = new RecordingJsInvoker();
        var tokenStore = new RecordingAuthTokenStore();
        var navigation = new TestNavigationManager();
        var accounts = new AccountSession(new RecordingSessionManager(), new SignInToken(jsInvoker, tokenStore), navigation);

        // Act
        await accounts.SwitchToAsync("session-1", TimeZoneInfo.Utc);

        // Assert
        jsInvoker.Cookies.Should().Equal((JwtAuthenticationOptions.CookieName, "jwt-session-1"));
        tokenStore.Token.Should().Be("jwt-session-1");
        navigation.Visits.Should().Equal((AppRoutes.Dashboard, true));
    }

    [Fact]
    public async Task ActivateAsync_StoresTheSessionsSignInAndStaysOnThePage()
    {
        // Arrange
        var tokenStore = new RecordingAuthTokenStore();
        var navigation = new TestNavigationManager();
        var accounts = new AccountSession(new RecordingSessionManager(), new SignInToken(new RecordingJsInvoker(), tokenStore), navigation);

        // Act
        await accounts.ActivateAsync("pending", TimeZoneInfo.Utc);

        // Assert
        tokenStore.Token.Should().Be("jwt-pending");
        navigation.Visits.Should().BeEmpty();
    }

    [Fact]
    public async Task TryRemoveAccountAsync_TheAccountSignedInHere_DeletesItForgetsTheSignInAndOpensTheLoginPage()
    {
        // Arrange
        var sessions = new RecordingSessionManager();
        var jsInvoker = new RecordingJsInvoker();
        var tokenStore = new RecordingAuthTokenStore();
        var navigation = new TestNavigationManager();
        var accounts = new AccountSession(sessions, new SignInToken(jsInvoker, tokenStore), navigation);

        // Act
        var deleted = await accounts.TryRemoveAccountAsync("session-1", isSignedInHere: true);

        // Assert
        deleted.Should().BeTrue();
        sessions.DeletedSessions.Should().Equal("session-1");
        jsInvoker.Cookies.Should().Equal((JwtAuthenticationOptions.CookieName, string.Empty));
        tokenStore.Cleared.Should().BeTrue();
        navigation.Visits.Should().Equal((AppRoutes.Login, true));
    }

    [Fact]
    public async Task TryRemoveAccountAsync_AnotherAccount_KeepsThePageSignedIn()
    {
        // Arrange
        var sessions = new RecordingSessionManager();
        var jsInvoker = new RecordingJsInvoker();
        var tokenStore = new RecordingAuthTokenStore();
        var navigation = new TestNavigationManager();
        var accounts = new AccountSession(sessions, new SignInToken(jsInvoker, tokenStore), navigation);

        // Act
        var deleted = await accounts.TryRemoveAccountAsync("session-2", isSignedInHere: false);

        // Assert
        deleted.Should().BeTrue();
        sessions.DeletedSessions.Should().Equal("session-2");
        jsInvoker.Cookies.Should().BeEmpty();
        tokenStore.Cleared.Should().BeFalse();
        navigation.Visits.Should().BeEmpty();
    }

    [Fact]
    public async Task TryRemoveAccountAsync_WhenTheDeletionFails_KeepsThePageSignedInAndSaysSo()
    {
        // Arrange
        var tokenStore = new RecordingAuthTokenStore();
        var navigation = new TestNavigationManager();
        var accounts = new AccountSession(
            new RecordingSessionManager { FailsToDelete = true }, new SignInToken(new RecordingJsInvoker(), tokenStore), navigation);

        // Act
        var deleted = await accounts.TryRemoveAccountAsync("session-1", isSignedInHere: true);

        // Assert
        deleted.Should().BeFalse();
        tokenStore.Cleared.Should().BeFalse();
        navigation.Visits.Should().BeEmpty();
    }

    [Fact]
    public async Task SignOutAsync_KeepsTheSessionAndItsData_AndOpensTheLoginPage()
    {
        // Arrange
        var sessions = new RecordingSessionManager();
        var jsInvoker = new RecordingJsInvoker();
        var tokenStore = new RecordingAuthTokenStore();
        var navigation = new TestNavigationManager();
        var accounts = new AccountSession(sessions, new SignInToken(jsInvoker, tokenStore), navigation);

        // Act
        await accounts.SignOutAsync();

        // Assert
        sessions.DeletedSessions.Should().BeEmpty();
        jsInvoker.Cookies.Should().Equal((JwtAuthenticationOptions.CookieName, string.Empty));
        tokenStore.Cleared.Should().BeTrue();
        navigation.Visits.Should().Equal((AppRoutes.Login, true));
    }

    [Fact]
    public async Task SignInWithAnotherAccountAsync_KeepsTheSessionAndItsData_AndOpensANewSignIn()
    {
        // Arrange
        var sessions = new RecordingSessionManager();
        var jsInvoker = new RecordingJsInvoker();
        var tokenStore = new RecordingAuthTokenStore();
        var navigation = new TestNavigationManager();
        var accounts = new AccountSession(sessions, new SignInToken(jsInvoker, tokenStore), navigation);

        // Act
        await accounts.SignInWithAnotherAccountAsync();

        // Assert
        sessions.DeletedSessions.Should().BeEmpty();
        jsInvoker.Cookies.Should().Equal((JwtAuthenticationOptions.CookieName, string.Empty));
        tokenStore.Cleared.Should().BeTrue();
        navigation.Visits.Should().Equal((AppRoutes.LoginWithAnotherAccount, true));
        AppRoutes.AsksForAnotherAccount(navigation.Uri).Should().BeTrue();
    }
}
