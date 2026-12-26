using MultiMessengerAnalytics.Application.Pages;
using MultiMessengerAnalytics.Application.Pages.Admin;
using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.Application.Pages.Channels;
using MultiMessengerAnalytics.Application.Pages.Dashboards;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.Global;

namespace MultiMessengerAnalytics.Application.Navigation;

/// <summary>Which pages a demo shows. Each routed page stands in one of the lists; one that stands in neither is closed.</summary>
public static class DemoPages
{
    public static IReadOnlyList<Type> Open { get; } =
    [
        typeof(Pages.Index),
        typeof(MainDashboard),
        typeof(DialogsDashboard),
        typeof(BotsDashboard),
        typeof(GroupsDashboard),
        typeof(ChannelsDashboard),
        typeof(DialogLoading),
        typeof(DialogStats),
        typeof(DialogWrapped),
        typeof(ChannelLoading),
        typeof(ChannelStats),
        typeof(GlobalStatistics),
        typeof(Glossary),
        typeof(About),
        typeof(NotFound),
    ];

    /// <summary>They sign in and out, change what is stored or tell of the server the demo runs on.</summary>
    public static IReadOnlyList<Type> Closed { get; } =
    [
        typeof(Login),
        typeof(Logout),
        typeof(Settings),
        typeof(GlobalLoading),
        typeof(CacheManagement),
        typeof(TelegramApiLog),
        typeof(WorkflowLog),
    ];

    public static bool IsOpen(Type page) => Open.Contains(page);
}
