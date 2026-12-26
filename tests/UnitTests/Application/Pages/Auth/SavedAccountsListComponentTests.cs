using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Auth;

public class SavedAccountsListComponentTests
{
    private const string Telegram = "Telegram";
    private const string TelegramExport = "Telegram export";
    private const string PlainLogin = "http://localhost" + AppRoutes.Login;

    [Fact]
    public void ASavedImport_IsMarkedAmongTheSavedAccounts()
    {
        // Arrange
        var (list, sessions, _) = SavedAccountsList(PlainLogin);
        sessions.Sessions.Add(new SessionInfo { SessionId = "import", ProviderName = TelegramExport, AccountName = "Остап" });

        // Act
        list.Initialize();

        // Assert
        list.Saved.Select(account => (account.SessionId, account.IsImport)).Should().Equal(("saved", false), ("import", true));
    }

    [Fact]
    public async Task AnAccountThatWouldNotOpen_IsMarked_AndLeadsToItsProvidersSignIn()
    {
        // Arrange
        var (list, sessions, signIns) = SavedAccountsList($"http://localhost{AppRoutes.Login}?not-opened=import");
        sessions.Sessions.Add(new SessionInfo { SessionId = "import", ProviderName = TelegramExport, AccountName = "Остап" });
        list.Initialize();

        // Act
        await list.OpenSaved(list.Saved.Single(account => account.SessionId == "import"));

        // Assert
        list.Saved.Select(account => (account.SessionId, account.NotOpened)).Should().Equal(("saved", false), ("import", true));
        signIns.Should().Equal(TelegramExport);
    }

    [Fact]
    public async Task AnAccountWhoseKeyIsLost_IsMarkedOnEveryVisit_AndLeadsToItsProvidersSignIn()
    {
        // Arrange
        var (list, sessions, signIns) = SavedAccountsList(PlainLogin);
        sessions.Sessions.Add(new SessionInfo { SessionId = "locked", ProviderName = TelegramExport, AccountName = "Остап", IsKeyLost = true });
        list.Initialize();

        // Act
        await list.OpenSaved(list.Saved.Single(account => account.SessionId == "locked"));

        // Assert
        list.Saved.Select(account => (account.SessionId, account.NotOpened)).Should().Equal(("saved", false), ("locked", true));
        signIns.Should().Equal(TelegramExport);
    }

    // The plain sign-out of a provider that failed on the way, such as a connection that dropped while it opened.
    [Fact]
    public async Task AnAccountLeftByAPlainSignOut_OpensTheSameSessionAgain()
    {
        // Arrange
        var (list, _, signIns) = SavedAccountsList(PlainLogin);
        list.Initialize();

        // Act
        await list.OpenSaved(list.Saved.Single());

        // Assert
        list.Saved.Single().NotOpened.Should().BeFalse();
        list.TestNavigation.LastUri.Should().Be(AppRoutes.Dashboard);
        list.TokenStore.Token.Should().Be("jwt-saved");
        signIns.Should().BeEmpty();
    }

    [Fact]
    public async Task AnAccountWhoseConnectionDropped_SaysSo_AndOpensTheSameSessionAgain()
    {
        // Arrange
        var (list, _, signIns) = SavedAccountsList("http://localhost" + AppRoutes.LogoutAfterDroppedConnection("saved"));
        list.Initialize();
        var account = list.Saved.Single();

        // Act
        await list.OpenSaved(account);

        // Assert
        account.Should().BeEquivalentTo(new { ConnectionDropped = true, NotOpened = false });
        account.Hint.Should().NotBeNull();
        list.TestNavigation.LastUri.Should().Be(AppRoutes.Dashboard);
        list.TokenStore.Token.Should().Be("jwt-saved");
        signIns.Should().BeEmpty();
    }

    [Fact]
    public void AnAccountTheAddressDoesNotHold_IsMarkedNowhere()
    {
        // Arrange
        var (list, _, _) = SavedAccountsList($"http://localhost{AppRoutes.Login}?not-opened=gone");

        // Act
        list.Initialize();

        // Assert
        list.Saved.Should().ContainSingle().Which.NotOpened.Should().BeFalse();
    }

    private static (TestSavedAccountsList List, RecordingSessionManager Sessions, List<string> SignIns) SavedAccountsList(string uri)
    {
        var sessions = new RecordingSessionManager();
        sessions.Sessions.Add(new SessionInfo { SessionId = "saved", ProviderName = Telegram, AccountName = "Остап" });
        var signIns = new List<string>();
        return (new TestSavedAccountsList(sessions, new TestNavigationManager(uri), signIns), sessions, signIns);
    }

    private sealed class TestSavedAccountsList : SavedAccountsListComponent
    {
        public TestSavedAccountsList(ISessionManager sessions, TestNavigationManager navigation, List<string> signIns)
        {
            var jsInvoker = new RecordingJsInvoker();
            TestNavigation = navigation;
            SessionManager = sessions;
            AccountSession = new AccountSession(sessions, new SignInToken(jsInvoker, TokenStore), navigation);
            ConversationProviderInfos = [new TelegramConversationProviderInfo(), new TelegramExportConversationProviderInfo()];
            JsInvoker = jsInvoker;
            Navigation = navigation;
            OnSignInAgain = EventCallback.Factory.Create<string>(signIns, signIns.Add);
        }

        public TestNavigationManager TestNavigation { get; }

        public RecordingAuthTokenStore TokenStore { get; } = new();

        public IReadOnlyList<SavedAccount> Saved => SavedAccounts;

        public void Initialize() => OnInitialized();

        public Task OpenSaved(SavedAccount account) => OpenAccount(account);
    }
}
