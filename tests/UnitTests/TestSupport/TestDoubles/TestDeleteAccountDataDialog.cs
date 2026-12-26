using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Account;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

/// <summary>The dialog a page renders for its deletion question, pressed "Clear data" on without a renderer.</summary>
public sealed class TestDeleteAccountDataDialog : DeleteAccountDataDialogComponent
{
    public TestDeleteAccountDataDialog(
        AccountDeletionPrompt prompt, AccountSession accountSession, string? signedInSessionId, Action? onDeleted = null)
    {
        Prompt = prompt;
        AccountSession = accountSession;
        SignedInSessionId = signedInSessionId;
        // Wrapped: a page's own method as the target would have the page render itself, and nothing renders here.
        if (onDeleted is not null)
            OnDeleted = EventCallback.Factory.Create(new object(), () => onDeleted());
    }

    public Task Confirm() => DeleteAsync();
}
