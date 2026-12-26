using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Navigation;

/// <summary>ProLayout highlights an item only while its own path is open; a page below an item finds it here.</summary>
public static class MenuKeys
{
    public const string Home = "home";
    public const string GlobalStatistics = "global-stat";
    public const string Settings = "settings";
    public const string Glossary = "glossary";
    public const string Diagnostics = "diagnostics";
    public const string TelegramApiLog = "diagnostics-telegram";
    public const string WorkflowLog = "diagnostics-workflows";
    public const string CacheManagement = "diagnostics-cache";

    private static readonly Dictionary<string, string> PageKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        [AppRoutes.Home] = Home,
        [AppRoutes.Dashboard] = Home,
        [AppRoutes.Dialogs] = ConversationLists.PrivateChats.MenuKey,
        [AppRoutes.Bots] = ConversationLists.Bots.MenuKey,
        [AppRoutes.Groups] = ConversationLists.Groups.MenuKey,
        [AppRoutes.Channels] = ConversationLists.Channels.MenuKey,
        [AppRoutes.Settings] = Settings,
        [AppRoutes.Glossary] = Glossary,
        [AppRoutes.TelegramApiLog] = TelegramApiLog,
        [AppRoutes.WorkflowLog] = WorkflowLog,
        [AppRoutes.CacheManagement] = CacheManagement,
    };

    public static bool IsItemPage(string path) => PageKeys.ContainsKey(PageOf(path));

    /// <summary>Null outside the menu, and for a chat the lists do not hold yet: only they tell a bot or a group from a
    /// private chat.</summary>
    public static string? ActiveOf(string path, Func<string, ConversationDescriptor?> conversationOf)
    {
        ArgumentNullException.ThrowIfNull(conversationOf);

        var page = PageOf(path);
        if (PageKeys.TryGetValue(page, out var key))
            return key;

        if (IsBelow(page, AppRoutes.GlobalSection))
            return GlobalStatistics;

        if (IsBelow(page, AppRoutes.Channels))
            return ConversationLists.Channels.MenuKey;

        if (IsBelow(page, AppRoutes.Dialogs))
        {
            var dialogId = page[(AppRoutes.Dialogs.Length + 1)..].Split('/')[0];
            return conversationOf(dialogId) is { } conversation ? ConversationLists.Of(conversation).MenuKey : null;
        }

        return null;
    }

    private static string PageOf(string path) => path.Length > 1 ? path.TrimEnd('/') : path;

    private static bool IsBelow(string page, string section) =>
        page.StartsWith(section + "/", StringComparison.OrdinalIgnoreCase);
}
