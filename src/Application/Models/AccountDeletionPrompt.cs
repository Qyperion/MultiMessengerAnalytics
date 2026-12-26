using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Models;

public sealed class AccountDeletionPrompt
{
    /// <summary>What every button, menu item and tooltip calls it: only this computer's copy and sign-in go, never the
    /// messenger's account.</summary>
    public const string ActionName = "Clear stored data";

    public const string DeletedMessage = "The stored data is cleared.";
    public const string FailedMessage = "Could not clear the stored data. Please try again.";

    public string? SessionId { get; private set; }

    /// <summary>Kept after <see cref="Close"/>: the dialog still shows it during its closing animation.</summary>
    public string AccountName { get; private set; } = string.Empty;

    public bool IsAsked => SessionId is not null;

    public bool IsDeleting { get; private set; }

    /// <summary>The account holds an imported export, so there is no download to delete or repeat.</summary>
    public bool IsImport { get; private set; }

    /// <summary>Kept after <see cref="Close"/>, like <see cref="AccountName"/>.</summary>
    public string MessengerName { get; private set; } = ProviderProfile.UnnamedMessenger;

    public void Ask(string sessionId, string accountName, bool isImport, string messengerName = ProviderProfile.UnnamedMessenger)
    {
        SessionId = sessionId;
        MessengerName = messengerName;
        AccountName = accountName;
        IsImport = isImport;
    }

    public void Ask(string sessionId, string accountName, string providerName, IEnumerable<IConversationProviderInfo> providers) =>
        Ask(sessionId, accountName, providers.ImportsFile(providerName), providers.MessengerNameOf(providerName));

    /// <summary>Not while the data is being deleted: nothing stops that, so the dialog stays until it is done.</summary>
    public void Close()
    {
        if (!IsDeleting)
            SessionId = null;
    }

    /// <summary>A page signed in with the deleted account is heading to the login page, so its prompt stays.</summary>
    public async Task<bool?> ConfirmAsync(AccountSession accounts, bool isSignedInHere)
    {
        if (SessionId is not { } sessionId)
            return null;

        IsDeleting = true;
        var deleted = await accounts.TryRemoveAccountAsync(sessionId, isSignedInHere).ConfigureAwait(true);
        if (!deleted || !isSignedInHere)
        {
            IsDeleting = false;
            Close();
        }

        return deleted;
    }
}
