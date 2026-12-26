using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Navigation;

/// <param name="Title">The nested tab's; null for a tab without a strip of its own, and for one the simple view's row
/// names on its own.</param>
public sealed record StatTabLink(string TabTitle, string? Title, string Url)
{
    public string Path => Title is null ? TabTitle : $"{TabTitle} → {Title}";

    /// <summary>The name it reads by without its group: the nested tab's, else the tab's.</summary>
    public string Name => Title ?? TabTitle;
}

/// <param name="row">The simple view's one row, whose names a link to a tab of its set takes; null in the full view.</param>
public sealed class StatTabLinks(
    string dialogId,
    IReadOnlyList<StatTabDefinition> visibleTabs,
    AnalysisPeriod period,
    StatTabRow? row = null)
{
    private IReadOnlyList<PageTabLink>? _tree;

    public IReadOnlyList<PageTabLink> Tree => _tree ??= PageTabLink.TreeOf(visibleTabs, tab => tab.Title, UrlOf);

    /// <summary><paramref name="subTabKey"/> is null for a leaf tab, and only for one.</summary>
    public StatTabLink? To(string tabKey, string? subTabKey)
    {
        var tab = visibleTabs.FirstOrDefault(tab => tab.Key == tabKey);
        if (tab is null)
            return null;

        if (subTabKey is null)
            return tab.Children.Count == 0 ? LinkTo(tabKey, null, tab.Title, null) : null;

        return tab.Children.FirstOrDefault(child => child.Key == subTabKey) is { } subTab
            ? LinkTo(tabKey, subTabKey, tab.Title, subTab.Title)
            : null;
    }

    public string UrlOf(string tabKey, string? subTabKey) =>
        AppRoutes.DialogStatistics(dialogId) + StatTabUrlState.ToQuery(tabKey, subTabKey, period: period);

    private StatTabLink LinkTo(string tabKey, string? subTabKey, string tabTitle, string? title) =>
        row?.RowTitleOf(tabKey, subTabKey) is { } rowTitle
            ? new StatTabLink(rowTitle, null, UrlOf(tabKey, subTabKey))
            : new StatTabLink(tabTitle, title, UrlOf(tabKey, subTabKey));
}
