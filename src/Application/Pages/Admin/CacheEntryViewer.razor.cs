using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Pages.Admin;

public class CacheEntryViewerComponent : ComponentBase
{
    /// <summary>The record shown; null keeps the viewer closed.</summary>
    [Parameter]
    public CacheEntryViewModel? Entry { get; set; }

    [Parameter]
    public EventCallback OnClose { get; set; }

    protected string Title => Entry is null
        ? "Cache record"
        : $"{Entry.Store} / {Entry.Id}";
}
