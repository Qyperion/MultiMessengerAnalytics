using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Navigation;

/// <summary>A tab of a statistics page with the address that opens it, for the list behind the sticky strip.</summary>
public sealed record PageTabLink(string Title, Icon Icon, string Url, IReadOnlyList<PageTabLink> SubTabs)
{
    /// <param name="urlOf">The address of a tab key and a sub-tab key; the sub-tab key is null for a tab of the first
    /// level.</param>
    public static IReadOnlyList<PageTabLink> TreeOf(
        IReadOnlyList<StatTabDefinition> tabs, Func<StatTabDefinition, string> titleOf, Func<string, string?, string> urlOf) =>
        [.. tabs.Select(tab => new PageTabLink(titleOf(tab), tab.Icon, urlOf(tab.Key, null),
            [.. tab.Children.Select(subTab => new PageTabLink(titleOf(subTab), subTab.Icon, urlOf(tab.Key, subTab.Key), []))]))];

    /// <param name="urlOf">As in <see cref="TreeOf"/>.</param>
    public static IReadOnlyList<PageTabLink> RowOf(IReadOnlyList<StatTabRowItem> row, Func<string, string?, string> urlOf) =>
        [.. row.Select(tab => new PageTabLink(tab.Title, tab.Icon, urlOf(tab.TabKey, tab.SubTabKey), []))];
}
