using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Layout;

/// <summary>Stands where a failure offers another try once the messenger ended the session: no try helps then. It leaves
/// the way an account that would not open leaves, so the sign-in page says so on the account's row, and that row starts
/// the messenger's sign-in, which comes back to this account.</summary>
public class SignInAgainButtonComponent : ComponentBase
{
    public const string Label = "Sign in again";

    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    [Inject]
    protected NavigationManager Navigation { get; set; } = default!;

    /// <summary>A small plain button, as in an alert; otherwise the page's primary one.</summary>
    [Parameter]
    public bool Small { get; set; }

    // A full load: the sign-out page drops the provider the messenger turned away, so the next sign-in opens a new one.
    protected void SignInAgain() =>
        Navigation.NavigateTo(AppRoutes.LogoutAfterNotOpened(AppState.SessionId), forceLoad: true);
}
