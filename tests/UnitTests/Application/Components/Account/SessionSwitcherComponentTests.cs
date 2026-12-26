using AwesomeAssertions;

using Microsoft.AspNetCore.Components.Authorization;

using MultiMessengerAnalytics.Application.Components.Account;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Account;

public class SessionSwitcherComponentTests
{
    [Fact]
    public async Task LogOut_KeepsTheAccountAndItsData()
    {
        // Arrange
        var (switcher, sessions, navigation) = await SwitcherAsync();

        // Act
        await switcher.LogOutHere();

        // Assert
        sessions.DeletedSessions.Should().BeEmpty();
        sessions.Sessions.Select(session => session.SessionId).Should().Equal("here", "other");
        navigation.Visits.Should().Equal((AppRoutes.Login, true));
    }

    [Fact]
    public async Task SigningInWithAnotherAccount_KeepsTheAccountAndOpensANewSignIn()
    {
        // Arrange
        var (switcher, sessions, navigation) = await SwitcherAsync();

        // Act
        await switcher.SignInWithAnother();

        // Assert
        sessions.DeletedSessions.Should().BeEmpty();
        sessions.Sessions.Select(session => session.SessionId).Should().Equal("here", "other");
        navigation.Visits.Should().Equal((AppRoutes.LoginWithAnotherAccount, true));
    }

    [Fact]
    public async Task AskingToDeleteAnAccount_DeletesNothingUntilConfirmed()
    {
        // Arrange
        var (switcher, sessions, _) = await SwitcherAsync();

        // Act
        switcher.AskToDelete("other");
        switcher.Keep();

        // Assert
        sessions.DeletedSessions.Should().BeEmpty();
        switcher.AskedAccount.Should().BeNull();
    }

    [Fact]
    public async Task ConfirmingTheDeletionOfAnotherAccount_DeletesItAndStaysSignedIn()
    {
        // Arrange
        var (switcher, sessions, navigation) = await SwitcherAsync();
        switcher.AskToDelete("other");

        // Act
        await switcher.Confirm();

        // Assert
        sessions.DeletedSessions.Should().Equal("other");
        navigation.Visits.Should().BeEmpty();
        switcher.AskedAccount.Should().BeNull();
    }

    [Fact]
    public async Task ConfirmingTheDeletionOfThisAccount_DeletesItAndOpensTheLoginPage()
    {
        // Arrange
        var (switcher, sessions, navigation) = await SwitcherAsync();
        switcher.AskToDelete("here");

        // Act
        await switcher.Confirm();

        // Assert
        sessions.DeletedSessions.Should().Equal("here");
        navigation.Visits.Should().Equal((AppRoutes.Login, true));
    }

    [Fact]
    public async Task TheMenuNamesTheAccountThisPageIsSignedInWith()
    {
        // Arrange & Act
        var (switcher, _, _) = await SwitcherAsync(signedInAs: "other");

        // Assert
        switcher.Label.Should().Be("Олена");
        switcher.Others.Select(session => session.SessionId).Should().Equal("here");
    }

    [Fact]
    public async Task WithoutASessionInThePagesSignIn_TheMenuOffersToSignIn()
    {
        // Arrange & Act
        var (switcher, _, _) = await SwitcherAsync(signedInAs: null);

        // Assert
        switcher.Label.Should().Be("Sign in");
        switcher.Others.Select(session => session.SessionId).Should().Equal("here", "other");
    }

    [Fact]
    public async Task AnotherPagesUnfinishedSignIn_IsNotOfferedAsAnAccountToSwitchTo()
    {
        // Arrange & Act
        var (switcher, _, _) = await SwitcherAsync(withAnUnfinishedSignIn: true);

        // Assert
        switcher.Others.Select(session => session.SessionId).Should().Equal("other");
    }

    [Fact]
    public async Task AnAccountWhoseKeyIsLost_IsNotOfferedAsAnAccountToSwitchTo()
    {
        // Arrange
        var (switcher, sessions, _) = await SwitcherAsync();
        sessions.Sessions.Add(new SessionInfo { SessionId = "locked", ProviderName = "Telegram", IsKeyLost = true });

        // Act
        await switcher.InitializeAsync();

        // Assert
        switcher.Others.Select(session => session.SessionId).Should().Equal("other");
    }

    [Fact]
    public async Task TheAvatar_ShowsThePhotoTheSessionKept_UntilThePageHasTheAccountsOwn()
    {
        // Arrange
        var (switcher, sessions, _) = await SwitcherAsync();
        sessions.Sessions[0].PhotoSrc = "kept";

        // Act & Assert
        switcher.PhotoSrc.Should().Be("kept");
        switcher.Name.Should().Be("Остап");

        var user = new DtoUser { Id = "1" };
        user.SetPhoto("fresh");
        switcher.SetUser(user);
        switcher.PhotoSrc.Should().Be("fresh");
    }

    [Fact]
    public async Task WithoutASessionInThePagesSignIn_TheAvatarHasNeitherPhotoNorName()
    {
        // Arrange & Act
        var (switcher, _, _) = await SwitcherAsync(signedInAs: null);

        // Assert
        switcher.PhotoSrc.Should().BeNull();
        switcher.Name.Should().BeEmpty();
    }

    [Fact]
    public async Task DeletingThisAccount_DeletesTheAccountThisPageIsSignedInWith()
    {
        // Arrange
        var (switcher, sessions, navigation) = await SwitcherAsync(signedInAs: "other");
        switcher.AskToDeleteThisAccount();

        // Act
        await switcher.Confirm();

        // Assert
        sessions.DeletedSessions.Should().Equal("other");
        navigation.Visits.Should().Equal((AppRoutes.Login, true));
    }

    private static async Task<(TestSessionSwitcher Switcher, RecordingSessionManager Sessions, TestNavigationManager Navigation)> SwitcherAsync(
        string? signedInAs = "here", bool withAnUnfinishedSignIn = false)
    {
        var sessions = new RecordingSessionManager();
        sessions.Sessions.Add(new SessionInfo { SessionId = "here", ProviderName = "Telegram", AccountName = "Остап" });
        sessions.Sessions.Add(new SessionInfo { SessionId = "other", ProviderName = "Telegram", AccountName = "Олена" });
        if (withAnUnfinishedSignIn)
            sessions.Sessions.Add(new SessionInfo { SessionId = "pending", ProviderName = "Telegram", IsPending = true });
        var navigation = new TestNavigationManager();
        var switcher = new TestSessionSwitcher(
            sessions, new AccountSession(sessions, new SignInToken(new RecordingJsInvoker(), new RecordingAuthTokenStore()), navigation), signedInAs);
        await switcher.InitializeAsync();
        return (switcher, sessions, navigation);
    }

    private sealed class TestSessionSwitcher : SessionSwitcherComponent
    {
        public TestSessionSwitcher(ISessionManager sessions, AccountSession accountSession, string? signedInAs)
        {
            SessionManager = sessions;
            AccountSession = accountSession;
            AppState = new ScopedAppState();
            ConversationProviderInfos = [];
            Claim[] claims = signedInAs is null ? [] : [new Claim(ClaimTypes.Sid, signedInAs)];
            var identity = new ClaimsIdentity(claims, "Test");
            AuthStateTask = Task.FromResult(new AuthenticationState(new UserPrincipal(identity)));
        }

        public Task InitializeAsync() => OnInitializedAsync();

        public string Label => SignedInLabel;

        public string Name => SignedInName;

        public string? PhotoSrc => SignedInPhotoSrc;

        public void SetUser(DtoUser user) => AppState.User = user;

        public IReadOnlyList<SessionInfo> Others => OtherSessions;

        public string? AskedAccount => AccountDeletion.SessionId;

        public Task LogOutHere() => SignOut();

        public Task SignInWithAnother() => SignInWithAnotherAccount();

        public void AskToDelete(string sessionId) =>
            AskToDeleteAccount(SessionManager.GetSession(sessionId) ?? throw new InvalidOperationException(sessionId));

        public void AskToDeleteThisAccount() =>
            AskToDeleteAccount(SignedInSession ?? throw new InvalidOperationException("Not signed in."));

        public void Keep() => AccountDeletion.Close();

        public Task Confirm() =>
            new TestDeleteAccountDataDialog(AccountDeletion, AccountSession, SignedInSession?.SessionId, ReloadSessions).Confirm();
    }
}
