using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Pages.Admin;

public class DiagnosticsLogActionsComponent : ComponentBase
{
    [Parameter]
    public bool AutoRefresh { get; set; }

    [Parameter]
    public EventCallback<bool> AutoRefreshChanged { get; set; }

    [Parameter]
    public EventCallback OnRefresh { get; set; }

    [Parameter]
    public EventCallback OnClear { get; set; }

    // Framework-set: every log names what its clear deletes.
    [Parameter, EditorRequired]
    public string ClearConfirmTitle { get; set; } = default!;
}
