using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Navigation;

/// <summary>A tab of the tab tree that the one-row strip shows; its sub-tab key is null for a tab without sub-tabs.</summary>
/// <param name="Title">The row's own name for it; null keeps the tree's.</param>
public sealed record StatTabPick(string TabKey, string? SubTabKey = null, string? Title = null);

/// <param name="IsGuest">Opened outside the row's set: it stands in the row only while it is open.</param>
public sealed record StatTabRowItem(string TabKey, string? SubTabKey, string Title, Icon Icon, Type ComponentType, bool IsGuest)
{
    /// <summary>Unique in the row, where a group's tabs share its tab key.</summary>
    public string PaneKey => SubTabKey is null ? TabKey : $"{TabKey}/{SubTabKey}";
}

public static class StatTabRowItemsExtensions
{
    extension(IReadOnlyList<StatTabRowItem> row)
    {
        /// <summary>Answers a click on the strip, whose event skips the page's render.</summary>
        /// <param name="shownTab">Read before and after the request: a page may answer it with the tab already open.</param>
        /// <param name="onFlipped">Runs only when another tab opened.</param>
        public void Open(
            string paneKey, Func<(string TabKey, string? SubTabKey)> shownTab, Action<StatTabRowItem> request, Action onFlipped, Func<Task> renderPageAsync)
        {
            if (row.FirstOrDefault(item => item.PaneKey == paneKey) is not { } picked)
                return;

            var shownBefore = shownTab();
            request(picked);
            if (shownTab() == shownBefore)
                return;

            onFlipped();

            // The page's render alone takes a guest the user left out of the strip.
            if (row.Any(item => item.IsGuest))
                _ = renderPageAsync();
        }
    }
}

/// <summary>The tabs of a tree that hold a view — a tab without sub-tabs or a group's sub-tab — in one row: those its set
/// picks and the tree shows, in the tree's order, and the open one as a guest when the set leaves it out. Each keeps the
/// tree's address.</summary>
/// <param name="titleOf">A tab's name on its page; null keeps the tree's.</param>
/// <param name="namesEveryGuestsGroup">A guest from a group always reads with the group's name in front, for a tree whose
/// sub-tabs' own names could pass for tabs of the row.</param>
public sealed class StatTabRow(
    IReadOnlyList<StatTabDefinition> visibleTabs,
    IReadOnlyList<StatTabPick> picks,
    Func<StatTabDefinition, string>? titleOf = null,
    bool namesEveryGuestsGroup = false)
{
    private const string PathSeparator = " › ";

    /// <summary>A group's sub-tab that opens: the requested one when the group has it, else the one the set picks there,
    /// else its first.</summary>
    public string? SubTabKeyOf(StatTabDefinition tab, string? requestedSubTabKey)
    {
        if (tab.Children.Count == 0)
            return null;

        return tab.Children.FirstOrDefault(child => child.Key == requestedSubTabKey)?.Key
               ?? tab.Children.FirstOrDefault(child => picks.Any(pick => pick.TabKey == tab.Key && pick.SubTabKey == child.Key))?.Key
               ?? tab.Children[0].Key;
    }

    public IReadOnlyList<StatTabRowItem> Items(string openTabKey, string? openSubTabKey)
    {
        var leaves = Leaves().Select(leaf => (Leaf: leaf, Pick: picks.FirstOrDefault(leaf.IsPickedBy))).ToList();
        var rowTitles = leaves
            .Where(entry => entry.Pick is not null)
            .Select(entry => RowTitleOf(entry.Leaf, entry.Pick!))
            .ToList();

        return
        [
            .. leaves
                .Where(entry => entry.Pick is not null || entry.Leaf.Is(openTabKey, openSubTabKey))
                .Select(entry => entry.Pick is { } pick
                    ? entry.Leaf.Item(RowTitleOf(entry.Leaf, pick), isGuest: false)
                    : entry.Leaf.Item(GuestTitleOf(entry.Leaf, rowTitles), isGuest: true)),
        ];
    }

    /// <summary>The name the row gives a tab of its set; null for a tab the set leaves out or the tree does not show.</summary>
    public string? RowTitleOf(string tabKey, string? subTabKey) =>
        Leaves().FirstOrDefault(leaf => leaf.Is(tabKey, subTabKey)) is { } leaf && picks.FirstOrDefault(leaf.IsPickedBy) is { } pick
            ? RowTitleOf(leaf, pick)
            : null;

    private string RowTitleOf(Leaf leaf, StatTabPick pick) => pick.Title ?? TitleOf(leaf.Tab);

    // A name the row or the tree already gives another tab takes its group's name in front, as a link to it reads.
    private string GuestTitleOf(Leaf guest, IEnumerable<string> rowTitles)
    {
        var title = TitleOf(guest.Tab);
        if (guest.Group is not { } group)
            return title;

        var otherTitles = rowTitles.Concat(visibleTabs
            .SelectMany(tab => tab.Children.Prepend(tab))
            .Where(tab => !ReferenceEquals(tab, guest.Tab))
            .Select(TitleOf));
        return namesEveryGuestsGroup || otherTitles.Contains(title, StringComparer.Ordinal)
            ? TitleOf(group) + PathSeparator + title
            : title;
    }

    private string TitleOf(StatTabDefinition tab) => titleOf?.Invoke(tab) ?? tab.Title;

    private IEnumerable<Leaf> Leaves() => visibleTabs.SelectMany(tab => tab.Children.Count == 0
        ? [new Leaf(null, tab)]
        : tab.Children.Select(child => new Leaf(tab, child)));

    /// <param name="Group">Null for a tab without sub-tabs.</param>
    private sealed record Leaf(StatTabDefinition? Group, StatTabDefinition Tab)
    {
        private string TabKey => Group?.Key ?? Tab.Key;

        private string? SubTabKey => Group is null ? null : Tab.Key;

        public bool Is(string tabKey, string? subTabKey) => TabKey == tabKey && SubTabKey == subTabKey;

        public bool IsPickedBy(StatTabPick pick) => Is(pick.TabKey, pick.SubTabKey);

        // Only a group's own entry has no component, and a group is never a tab of the row.
        public StatTabRowItem Item(string title, bool isGuest) =>
            new(TabKey, SubTabKey, title, Tab.Icon, Tab.ComponentType!, isGuest);
    }
}
