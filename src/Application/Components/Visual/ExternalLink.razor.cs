using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Services;

using Serilog;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ExternalLinkComponent : ComponentBase
{
    [Inject]
    protected IExternalLinkOpener LinkOpener { get; set; } = default!;

    [Parameter, EditorRequired] public string Href { get; set; } = string.Empty;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected async Task OpenAsync()
    {
        if (!LinkOpener.OpensInSystemBrowser)
            return;

        try
        {
            await LinkOpener.OpenAsync(Href);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to open {Url} in the system browser", Href);
        }
    }
}
