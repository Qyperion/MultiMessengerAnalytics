using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Layout;

/// <summary>Says what could not be read, and reads it again on request — or leads to sign-in once the messenger ended
/// the session.</summary>
public class FailureAlertComponent : ComponentBase
{
    [Parameter, EditorRequired]
    public string Heading { get; set; } = string.Empty;

    [Parameter, EditorRequired]
    public string Reason { get; set; } = string.Empty;

    [Parameter]
    public EventCallback OnRetry { get; set; }

    /// <summary>The messenger ended the session: no try helps, so the alert leads to sign-in instead.</summary>
    [Parameter]
    public bool SessionEnded { get; set; }

    protected Task RetryAsync() => OnRetry.InvokeAsync();
}
