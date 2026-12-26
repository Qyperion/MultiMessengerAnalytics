using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Layout;

/// <summary>Rendered hidden: <c>js/page-contents.js</c> shows a copy of it under the tab name of the stuck strip, so the
/// list follows the page's tabs and their addresses without the strip itself re-rendering.</summary>
public class PageTabMenuComponent : ComponentBase
{
    [CascadingParameter(Name = CascadeNames.PageTabs)]
    public IReadOnlyList<PageTabLink>? Tabs { get; set; }
}
