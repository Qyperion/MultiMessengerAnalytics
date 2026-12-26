using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;

using Serilog;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class SavedAccountsListComponent : BasicComponent
{
    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    [Inject]
    protected AccountSession AccountSession { get; set; } = default!;

    [Inject]
    protected IReadOnlyCollection<IConversationProviderInfo> ConversationProviderInfos { get; set; } = default!;

    [Parameter]
    public bool OffersFileImport { get; set; }

    /// <summary>Starts the sign-in of the named provider, for an account it would not open: a sign-in of the same
    /// account joins it, so the sign-in's first step is the way back into it.</summary>
    [Parameter]
    public EventCallback<string> OnSignInAgain { get; set; }

    protected const int AvatarPixels = 40;

    protected IReadOnlyList<SavedAccount> SavedAccounts { get; private set; } = [];

    protected string? ResumingSessionId { get; private set; }

    protected AccountDeletionPrompt AccountDeletion { get; } = new();

    private string? _notOpenedSessionId;
    private string? _droppedConnectionSessionId;

    protected override void OnInitialized()
    {
        _notOpenedSessionId = AppRoutes.NotOpenedAccountIn(Navigation.Uri);
        _droppedConnectionSessionId = AppRoutes.DroppedConnectionAccountIn(Navigation.Uri);
        LoadSavedAccounts();
    }

    protected void AskToDeleteAccount(SavedAccount account) =>
        AccountDeletion.Ask(account.SessionId, account.Name, account.ProviderName, ConversationProviderInfos);

    protected Task OpenAccount(SavedAccount account) =>
        account.NotOpened ? OnSignInAgain.InvokeAsync(account.ProviderName) : ResumeSession(account.SessionId);

    private async Task ResumeSession(string sessionId)
    {
        ResumingSessionId = sessionId;
        try
        {
            await AccountSession.SwitchToAsync(sessionId, await BrowserTimeZoneAsync());
        }
        catch (Exception ex)
        {
            ResumingSessionId = null;
            Log.Error(ex, "Failed to resume session {SessionId}", sessionId);
            await NotifyAsync("Could not resume the account. Please sign in again.", NotificationType.Error);
        }
    }

    protected void LoadSavedAccounts()
    {
        var nowUtc = DateTime.UtcNow;
        var sessions = SessionManager.ListResumableSessions();
        SavedAccounts = sessions
            .Select(session => SavedAccount.Of(
                session,
                nowUtc,
                ConversationProviderInfos.ImportsFile(session.ProviderName),
                notOpened: session.IsKeyLost || session.SessionId == _notOpenedSessionId,
                connectionDropped: session.SessionId == _droppedConnectionSessionId,
                hasNamesake: SavedAccount.HasNamesake(session, sessions)))
            .ToList();
    }
}
