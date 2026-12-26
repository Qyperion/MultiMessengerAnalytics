using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.ConversationProvider;

using Serilog;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class SelectDataProviderComponent : BasicComponent
{
    /// <summary>Offered while no messenger's ways are shown.</summary>
    [Parameter]
    public IReadOnlyList<SignInMessenger> Messengers { get; set; } = [];

    /// <summary>The ways into the messenger on the screen; empty on the list of messengers.</summary>
    [Parameter]
    public IReadOnlyList<IConversationProviderInfo> Ways { get; set; } = [];

    [Parameter]
    public EventCallback<string> Proceed { get; set; }

    [Parameter]
    public EventCallback<SignInMessenger> OnOpenMessenger { get; set; }

    protected string? ProceedingWith { get; private set; }

    protected bool IsProceeding => ProceedingWith is not null;

    protected static string WayClass(IConversationProviderInfo way) => way.ImportsFile ? "choice-card sign-in-way" : "choice-card sign-in-way sign-in-way--account";

    protected bool IsEntering(SignInMessenger messenger) =>
        ProceedingWith is not null && ProceedingWith == messenger.DirectWay?.ProviderName;

    protected Task Choose(SignInMessenger messenger) => messenger.DirectWay is { } way
        ? ProceedWith(way.ProviderName)
        : OnOpenMessenger.InvokeAsync(messenger);

    // The sign-in page catches what goes wrong in the provider's first step.
    protected async Task ProceedWith(string provider)
    {
        if (IsProceeding || !Proceed.HasDelegate)
            return;

        Log.Debug("SelectDataProviderComponent: proceeding with provider {Provider}", provider);

        ProceedingWith = provider;
        try
        {
            await Proceed.InvokeAsync(provider);
        }
        finally
        {
            ProceedingWith = null;
            await StateHasChangedSafeAsync();
        }
    }
}
