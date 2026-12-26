using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class AccountDeletionPromptTests
{
    [Fact]
    public void Ask_KeepsTheMessengerOfTheAccount_ForTheDialogToName()
    {
        // Arrange
        var prompt = new AccountDeletionPrompt();

        // Act
        prompt.Ask("export", "Остап", isImport: true, messengerName: "Instagram");
        prompt.Close();

        // Assert
        prompt.MessengerName.Should().Be("Instagram");
    }

    [Fact]
    public async Task ConfirmAsync_NothingAsked_DeletesNothing()
    {
        // Arrange
        var sessions = new RecordingSessionManager();
        var prompt = new AccountDeletionPrompt();

        // Act
        var deleted = await prompt.ConfirmAsync(AccountsOver(sessions), isSignedInHere: false);

        // Assert
        deleted.Should().BeNull();
        sessions.DeletedSessions.Should().BeEmpty();
    }

    [Fact]
    public void Ask_AnImport_RemembersIt_SoTheDialogSpeaksOfTheExport()
    {
        // Arrange
        var prompt = new AccountDeletionPrompt();

        // Act
        prompt.Ask("export", "Остап", isImport: true);

        // Assert
        prompt.IsImport.Should().BeTrue();
        prompt.AccountName.Should().Be("Остап");
    }

    [Fact]
    public async Task ConfirmAsync_AnotherAccount_DeletesItAndCloses()
    {
        // Arrange
        var sessions = new RecordingSessionManager();
        var prompt = new AccountDeletionPrompt();
        prompt.Ask("other", "Олена", isImport: false);

        // Act
        var deleted = await prompt.ConfirmAsync(AccountsOver(sessions), isSignedInHere: false);

        // Assert
        deleted.Should().BeTrue();
        sessions.DeletedSessions.Should().Equal("other");
        prompt.IsAsked.Should().BeFalse();
        prompt.IsDeleting.Should().BeFalse();
    }

    [Fact]
    public async Task ConfirmAsync_TheAccountSignedInHere_StaysOpenWhileThePageLeavesForTheLoginPage()
    {
        // Arrange
        var prompt = new AccountDeletionPrompt();
        prompt.Ask("here", "Остап", isImport: false);

        // Act
        var deleted = await prompt.ConfirmAsync(AccountsOver(new RecordingSessionManager()), isSignedInHere: true);

        // Assert
        deleted.Should().BeTrue();
        prompt.IsAsked.Should().BeTrue();
        prompt.IsDeleting.Should().BeTrue();
    }

    [Fact]
    public async Task ConfirmAsync_WhenTheDeletionFails_Closes()
    {
        // Arrange
        var prompt = new AccountDeletionPrompt();
        prompt.Ask("here", "Остап", isImport: false);

        // Act
        var deleted = await prompt.ConfirmAsync(
            AccountsOver(new RecordingSessionManager { FailsToDelete = true }), isSignedInHere: true);

        // Assert
        deleted.Should().BeFalse();
        prompt.IsAsked.Should().BeFalse();
        prompt.IsDeleting.Should().BeFalse();
    }

    [Fact]
    public async Task Close_WhileTheDataIsBeingDeleted_LeavesTheDialogOpenUntilItIsDone()
    {
        // Arrange
        var deletion = new TaskCompletionSource();
        var prompt = new AccountDeletionPrompt();
        prompt.Ask("other", "Олена", isImport: false);

        // Act
        var confirming = prompt.ConfirmAsync(AccountsOver(new RecordingSessionManager { Deletion = deletion.Task }), isSignedInHere: false);
        prompt.Close();
        var askedMeanwhile = prompt.IsAsked;
        deletion.SetResult();
        await confirming;

        // Assert
        askedMeanwhile.Should().BeTrue();
        prompt.IsAsked.Should().BeFalse();
    }

    [Fact]
    public void Close_KeepsTheAccountNameForTheClosingDialog()
    {
        // Arrange
        var prompt = new AccountDeletionPrompt();
        prompt.Ask("other", "Олена", isImport: false);

        // Act
        prompt.Close();

        // Assert
        prompt.IsAsked.Should().BeFalse();
        prompt.AccountName.Should().Be("Олена");
    }

    private static AccountSession AccountsOver(RecordingSessionManager sessions) =>
        new(sessions, new SignInToken(new RecordingJsInvoker(), new RecordingAuthTokenStore()), new TestNavigationManager());
}
