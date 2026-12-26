using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Account;

public class DeleteAccountDataDialogTests
{
    [Fact]
    public async Task DeletingAnotherAccount_TellsThePage_AndCloses()
    {
        // Arrange
        var (sessions, accounts, navigation) = Accounts();
        var prompt = new AccountDeletionPrompt();
        prompt.Ask("other", "Олена", isImport: false);
        var told = 0;

        // Act
        await new TestDeleteAccountDataDialog(prompt, accounts, signedInSessionId: "here", () => told++).Confirm();

        // Assert
        sessions.DeletedSessions.Should().Equal("other");
        told.Should().Be(1);
        prompt.IsAsked.Should().BeFalse();
        navigation.Visits.Should().BeEmpty();
    }

    [Fact]
    public async Task DeletingThePagesOwnAccount_TellsThePageNothing_AndOpensTheLoginPage()
    {
        // Arrange
        var (sessions, accounts, navigation) = Accounts();
        var prompt = new AccountDeletionPrompt();
        prompt.Ask("here", "Остап", isImport: false);
        var told = 0;

        // Act
        await new TestDeleteAccountDataDialog(prompt, accounts, signedInSessionId: "here", () => told++).Confirm();

        // Assert
        sessions.DeletedSessions.Should().Equal("here");
        told.Should().Be(0);
        navigation.Visits.Should().Equal((AppRoutes.Login, true));
    }

    [Fact]
    public async Task OnAPageSignedInWithNoAccount_EveryDeletedAccountIsAnotherOne()
    {
        // Arrange
        var (sessions, accounts, navigation) = Accounts();
        var prompt = new AccountDeletionPrompt();
        prompt.Ask("here", "Остап", isImport: false);
        var told = 0;

        // Act
        await new TestDeleteAccountDataDialog(prompt, accounts, signedInSessionId: null, () => told++).Confirm();

        // Assert
        sessions.DeletedSessions.Should().Equal("here");
        told.Should().Be(1);
        navigation.Visits.Should().BeEmpty();
    }

    [Fact]
    public async Task AFailedDeletion_TellsThePageNothing_AndCloses()
    {
        // Arrange
        var (_, accounts, _) = Accounts(failsToDelete: true);
        var prompt = new AccountDeletionPrompt();
        prompt.Ask("other", "Олена", isImport: false);
        var told = 0;

        // Act
        await new TestDeleteAccountDataDialog(prompt, accounts, signedInSessionId: "here", () => told++).Confirm();

        // Assert
        told.Should().Be(0);
        prompt.IsAsked.Should().BeFalse();
    }

    private static (RecordingSessionManager Sessions, AccountSession Accounts, TestNavigationManager Navigation) Accounts(
        bool failsToDelete = false)
    {
        var sessions = new RecordingSessionManager { FailsToDelete = failsToDelete };
        sessions.Sessions.Add(new SessionInfo { SessionId = "here", ProviderName = "Telegram", AccountName = "Остап" });
        sessions.Sessions.Add(new SessionInfo { SessionId = "other", ProviderName = "Telegram", AccountName = "Олена" });
        var navigation = new TestNavigationManager();
        var accounts = new AccountSession(sessions, new SignInToken(new RecordingJsInvoker(), new RecordingAuthTokenStore()), navigation);
        return (sessions, accounts, navigation);
    }
}
