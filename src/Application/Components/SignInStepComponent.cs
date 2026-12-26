using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.Application.Components;

/// <summary>A step of the sign-in. The page that shows it takes what the step gives, turns to the next step and catches
/// what goes wrong: a step turned down comes back as <see cref="Error"/>.</summary>
public abstract class SignInStepComponent : BasicComponent
{
    [Parameter]
    public EventCallback<IAuthProvider> Proceed { get; set; }

    [Parameter]
    public string? Error { get; set; }

    [Parameter]
    public EventCallback<string?> ErrorChanged { get; set; }

    [Parameter]
    public EventCallback OnBack { get; set; }

    protected bool IsProceeding { get; private set; }

    protected Task ClearError() => Error is null ? Task.CompletedTask : ErrorChanged.InvokeAsync(null);

    /// <summary>Does nothing while the step is already handed on: a second press waits for the first.</summary>
    protected async Task ProceedWith(IAuthProvider step)
    {
        if (IsProceeding)
            return;

        IsProceeding = true;
        try
        {
            await Proceed.InvokeAsync(step);
        }
        finally
        {
            IsProceeding = false;
            await StateHasChangedSafeAsync();
        }
    }
}
