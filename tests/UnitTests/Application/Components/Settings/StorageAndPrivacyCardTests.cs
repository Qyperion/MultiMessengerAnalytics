using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Settings;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Settings;

public class StorageAndPrivacyCardTests
{
    [Fact]
    public async Task DeleteAccountData_RemovesTheSessionThisPageIsSignedInWith_AndOpensTheLoginPage()
    {
        // Arrange
        var sessions = new RecordingSessionManager();
        var navigation = new TestNavigationManager();
        var card = new TestCard(TestCircuit.SignedIn(new Claim(ClaimTypes.Sid, "session-here")), sessions);
        var accounts = new AccountSession(sessions, new SignInToken(new RecordingJsInvoker(), new NullAuthTokenStore()), navigation);

        // Act
        card.AskToDeleteData();
        await new TestDeleteAccountDataDialog(card.Prompt, accounts, card.SignedInSession).Confirm();

        // Assert
        sessions.DeletedSessions.Should().Equal("session-here");
        navigation.Visits.Should().Equal((AppRoutes.Login, true));
    }

    [Theory]
    [InlineData(true, "These chats were read from export files on this computer, with no connection to WhatsApp at all.")]
    [InlineData(false, "The app only reads from WhatsApp: it never sends, edits or deletes anything there.")]
    public void WhatItReads_IsTheFileOfAnImport_AndTheMessengerOfALiveAccount(bool isImport, string expected)
    {
        // Arrange
        var state = TestCircuit.SignedIn(new Claim(CustomClaimTypes.DataProvider, WhatsAppConversationProviderInfo.Name));
        state.Services.DataProvider = new FakeDataProvider { MessengerName = WhatsAppConversationProviderInfo.MessengerDisplayName };

        // Act
        var card = new TestCard(state, new RecordingSessionManager(), isImport ? [new WhatsAppConversationProviderInfo()] : []);

        // Assert
        card.Reads.Should().Be(expected);
    }

    private sealed class TestCard : StorageAndPrivacyCardComponent
    {
        public TestCard(ScopedAppState appState, ISessionManager sessions, IReadOnlyCollection<IConversationProviderInfo>? providers = null)
        {
            AppState = appState;
            SessionManager = sessions;
            ConversationProviderInfos = providers ?? [];
        }

        public AccountDeletionPrompt Prompt => AccountDeletion;

        public string Reads => WhatItReads;

        public string? SignedInSession => SignedInSessionId;

        public void AskToDeleteData() => AskToDeleteAccountData();
    }
}
