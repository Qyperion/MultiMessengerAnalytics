using AntDesign;

using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class OwnApiIdFieldsComponent : ComponentBase
{
    // Framework-set. Owned by the circuit's sign-in progress, so typed values outlive this component.
    [Parameter, EditorRequired]
    public OwnApiIdInput Input { get; set; } = default!;

    /// <summary>Named only when the page offers another way in, which the fields do not belong to.</summary>
    [Parameter]
    public string? ProviderName { get; set; }

    protected string ToggleLabel => ProviderName is { Length: > 0 } provider
        ? $"Advanced: sign in to {provider} with your own API ID"
        : "Advanced: use your own API ID";

    protected Form<OwnApiIdInput>? Form { get; set; }

    protected bool IsOpen { get; private set; }

    // Applied after the render that opens the fields: a closed panel has no form to put the messages in yet.
    private OwnApiIdCheck? _problemsToShow;
    private bool _apiIdErrorShown;
    private bool _apiHashErrorShown;

    protected override void OnInitialized() => IsOpen = !Input.IsEmpty;

    public void ShowProblems(OwnApiIdCheck check)
    {
        IsOpen = true;
        _problemsToShow = check;
        StateHasChanged();
    }

    protected override void OnAfterRender(bool firstRender)
    {
        if (_problemsToShow is not { } check || Form is not { } form)
            return;

        _problemsToShow = null;
        form.SetValidationMessages(nameof(OwnApiIdInput.ApiId), MessagesOf(check.ApiIdError));
        form.SetValidationMessages(nameof(OwnApiIdInput.ApiHash), MessagesOf(check.ApiHashError));
        _apiIdErrorShown = check.ApiIdError is not null;
        _apiHashErrorShown = check.ApiHashError is not null;
    }

    protected void Toggle() => IsOpen = !IsOpen;

    protected void ClearApiIdError()
    {
        if (!_apiIdErrorShown)
            return;

        Form?.SetValidationMessages(nameof(OwnApiIdInput.ApiId), []);
        _apiIdErrorShown = false;
    }

    protected void ClearApiHashError()
    {
        if (!_apiHashErrorShown)
            return;

        Form?.SetValidationMessages(nameof(OwnApiIdInput.ApiHash), []);
        _apiHashErrorShown = false;
    }

    private static string[] MessagesOf(string? error) => error is null ? [] : [error];
}
