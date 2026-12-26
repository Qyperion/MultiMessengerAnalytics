using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Layout;

/// <summary>A page's browser tab title and its breadcrumbs from Home, drawn in the layout's top bar.</summary>
public class PageCrumbsComponent : ComponentBase
{
    public const string HeaderSection = "page-crumbs";

    /// <summary>Names the browser tab; a page whose name is not known yet keeps the bare app name.</summary>
    [Parameter]
    public string? PageName { get; set; }

    /// <summary>The whole browser tab title, for a page that words it otherwise than by its name.</summary>
    [Parameter]
    public string? TabTitle { get; set; }

    [Parameter]
    public IReadOnlyList<PageCrumb> Trail { get; set; } = [];

    [Parameter]
    public bool StartsAtHome { get; set; } = true;

    protected string ShownTabTitle => TabTitle ?? BrowserTitle.Of(PageName);
}
