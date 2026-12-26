using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.Application.Components.Account;

public class DeleteAccountDataDialogComponent : BasicComponent
{
    [Inject]
    protected AccountSession AccountSession { get; set; } = default!;

    // Framework-set: the page that offers the deletion asks the question.
    [Parameter, EditorRequired]
    public AccountDeletionPrompt Prompt { get; set; } = default!;

    /// <summary>The account this page is signed in with; its deletion takes the page to the sign-in.</summary>
    [Parameter]
    public string? SignedInSessionId { get; set; }

    /// <summary>Another account than the page's own is deleted, so what lists the accounts is out of date.</summary>
    [Parameter]
    public EventCallback OnDeleted { get; set; }

    protected async Task DeleteAsync()
    {
        var isSignedInHere = Prompt.SessionId is { } sessionId && sessionId == SignedInSessionId;
        switch (await Prompt.ConfirmAsync(AccountSession, isSignedInHere))
        {
            case true when !isSignedInHere:
                await OnDeleted.InvokeAsync();
                await NotifyAsync(AccountDeletionPrompt.DeletedMessage, NotificationType.Success);
                break;
            case false:
                await NotifyAsync(AccountDeletionPrompt.FailedMessage, NotificationType.Error);
                break;
        }
    }
}
