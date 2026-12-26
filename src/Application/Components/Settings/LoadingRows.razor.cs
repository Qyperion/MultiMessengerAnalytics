using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Components.Settings;

public class LoadingRowsComponent : ComponentBase
{
    public const string KeepDownloadedDataTitle = "Keep downloaded data on this computer";

    public const string FindWhoReactedTitle = "Find out who reacted in groups";

    [Parameter] public LoadingOptions Options { get; set; } = new(KeepsDownloadedData: true, FindsWhoReacted: true);

    [Parameter] public bool KeepDownloadedData { get; set; }

    [Parameter] public EventCallback<bool> KeepDownloadedDataChanged { get; set; }

    [Parameter] public bool FetchWhoReacted { get; set; }

    [Parameter] public EventCallback<bool> FetchWhoReactedChanged { get; set; }

    [Parameter] public RenderFragment? KeptParts { get; set; }
}
