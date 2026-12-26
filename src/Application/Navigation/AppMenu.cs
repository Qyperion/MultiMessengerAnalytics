using AntDesign.ProLayout;

using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Navigation;

public static class AppMenu
{
    /// <param name="apiLogOf">The messenger whose API calls the log keeps; null for a provider that makes none, as an
    /// import.</param>
    /// <param name="offers">Whether the session's messenger has a kind of conversation; every kind when not given.</param>
    /// <param name="isDemo">Leaves out the pages a demo has closed (<see cref="DemoPages"/>).</param>
    public static MenuDataItem[] Build(
        bool showDiagnostics, string? apiLogOf = null, Func<ConversationKinds, bool>? offers = null, bool isDemo = false)
    {
        List<MenuDataItem> menu =
        [
            Item("Home", AppRoutes.Dashboard, MenuKeys.Home, "dashboard"),
            Item("Global statistics", AppRoutes.GlobalStatistics, MenuKeys.GlobalStatistics, "bar-chart"),
            .. ConversationLists.Shown(offers).Select(list => Item(list.Title, list.Route, list.MenuKey, list.Icon)),
            .. isDemo ? [] : new[] { Item("Settings", AppRoutes.Settings, MenuKeys.Settings, "setting") },
            Item("Glossary", AppRoutes.Glossary, MenuKeys.Glossary, "question-circle"),
        ];

        if (showDiagnostics && !isDemo)
        {
            menu.Add(new MenuDataItem
            {
                Name = "Diagnostics",
                Key = MenuKeys.Diagnostics,
                Icon = "monitor",
                Children =
                [
                    .. (apiLogOf is null ? [] : new[] { Item($"{apiLogOf} API", AppRoutes.TelegramApiLog, MenuKeys.TelegramApiLog, "api") }),
                    Item("Workflows", AppRoutes.WorkflowLog, MenuKeys.WorkflowLog, "partition"),
                    Item("Cache", AppRoutes.CacheManagement, MenuKeys.CacheManagement, "database"),
                ],
            });
        }

        return [.. menu];
    }

    private static MenuDataItem Item(string name, string path, string key, string icon) =>
        new() { Name = name, Path = path, Key = key, Icon = icon };
}
