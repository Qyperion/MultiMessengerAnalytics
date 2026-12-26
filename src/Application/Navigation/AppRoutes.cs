using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using System.Globalization;
using System.Web;

namespace MultiMessengerAnalytics.Application.Navigation;

/// <summary>A page at a fixed address takes it from here through <c>@attribute [Route(...)]</c>; a page whose address
/// carries a parameter keeps its <c>@page</c> template, which names the parameter the page binds.</summary>
public static class AppRoutes
{
    // The layout matches these to hide its footer on both and its sidebar on Wrapped.
    public const string StatisticsSegment = "/statistics";
    public const string WrappedSegment = "/wrapped";

    public const string Home = "/";
    public const string Dashboard = "/dashboard";
    public const string Dialogs = "/dialogs";
    public const string Bots = "/bots";
    public const string Groups = "/groups";
    public const string Channels = "/channels";
    public const string Login = "/login";
    public const string Logout = "/logout";
    public const string Settings = "/settings";
    public const string StatisticsSettings = Settings + "#statistics";
    public const string DayStartSetting = Settings + "#day-start";
    public const string Glossary = "/glossary";
    public const string GlobalSection = "/global";
    public const string GlobalStatistics = GlobalSection + StatisticsSegment;
    public const string GlobalLoading = GlobalSection + "/loading";
    public const string About = "/about";
    public const string TelegramApiLog = "/diagnostics/telegram";
    public const string WorkflowLog = "/diagnostics/workflows";
    public const string CacheManagement = "/cache-management";
    public const string NotFound = "/notfound";

    private const string ImportUploadPrefix = "/import/upload";
    public const string ImportUploadTicketParameter = "ticket";
    public const string ImportUploadPattern = ImportUploadPrefix + "/{" + ImportUploadTicketParameter + "}";

    public const string GlossaryScopeQueryKey = "scope";

    public const string GlobalScopeQueryKey = "scope";
    public const string GlobalPrivateScopeKey = "private";
    public const string GlobalGroupScopeKey = "groups";

    private const string AnotherAccountQueryKey = "account";
    private const string AnotherAccountQueryValue = "new";
    private const string NotOpenedAccountQueryKey = "not-opened";
    private const string DroppedConnectionQueryKey = "connection-dropped";

    public const string LoginWithAnotherAccount = $"{Login}?{AnotherAccountQueryKey}={AnotherAccountQueryValue}";

    public static bool AsksForAnotherAccount(string uri) =>
        HttpUtility.ParseQueryString(new Uri(uri).Query)[AnotherAccountQueryKey] == AnotherAccountQueryValue;

    /// <summary>The sign-out after an account whose provider would not open; it carries the account to the login page,
    /// which says so on the account's row.</summary>
    public static string LogoutAfterNotOpened(string sessionId) =>
        $"{Logout}?{NotOpenedAccountQueryKey}={Uri.EscapeDataString(sessionId)}";

    public static string? NotOpenedAccountIn(string uri) =>
        HttpUtility.ParseQueryString(new Uri(uri).Query)[NotOpenedAccountQueryKey];

    /// <summary>The sign-out after the connection dropped while an account was opening; the account itself still opens,
    /// so the login page only explains on its row why it is back there.</summary>
    public static string LogoutAfterDroppedConnection(string sessionId) =>
        $"{Logout}?{DroppedConnectionQueryKey}={Uri.EscapeDataString(sessionId)}";

    public static string? DroppedConnectionAccountIn(string uri) =>
        HttpUtility.ParseQueryString(new Uri(uri).Query)[DroppedConnectionQueryKey];

    public static string AboutAt(string anchor) => $"{About}#{anchor}";

    public static string ImportUpload(string ticketId) => $"{ImportUploadPrefix}/{ticketId}";

    public static string GlossaryFor(GlossaryScope scope) => $"{Glossary}?{GlossaryScopeQueryKey}={GlossaryView.QueryValue(scope)}";

    public static string GlobalScopeKeyOf(DialogKind scope) => scope == DialogKind.Group ? GlobalGroupScopeKey : GlobalPrivateScopeKey;

    public static string GlobalStatisticsFor(DialogKind scope) => $"{GlobalStatistics}?{GlobalScopeQueryKey}={GlobalScopeKeyOf(scope)}";

    /// <summary>Carries the scope, so the picker's way back returns to it.</summary>
    public static string GlobalLoadingFor(DialogKind scope) => $"{GlobalLoading}?{GlobalScopeQueryKey}={GlobalScopeKeyOf(scope)}";

    /// <summary>Null when the address names no scope.</summary>
    public static DialogKind? GlobalScopeIn(string uri) =>
        GlobalScopeOfKey(HttpUtility.ParseQueryString(new Uri(uri).Query)[GlobalScopeQueryKey]);

    /// <summary>Null for a key that names no scope.</summary>
    public static DialogKind? GlobalScopeOfKey(string? key)
    {
        if (string.Equals(key, GlobalGroupScopeKey, StringComparison.OrdinalIgnoreCase))
            return DialogKind.Group;

        return string.Equals(key, GlobalPrivateScopeKey, StringComparison.OrdinalIgnoreCase) ? DialogKind.Private : null;
    }

    public static string GlobalLoadingOf(GlobalLoadingProgress? run) =>
        run?.OpenedFromScope is { } scope ? GlobalLoadingFor(scope) : GlobalLoading;

    public static string GlobalStatisticsAfterRun(GlobalLoadingProgress run) =>
        GlobalStatisticsAfterRun(run.Selections, run.OpenedFromScope);

    /// <summary>A run over both kinds returns to the scope it was opened from.</summary>
    public static string GlobalStatisticsAfterRun(IReadOnlyList<GlobalChatSelection> selections, DialogKind? openedFromScope)
    {
        if (selections.Select(selection => selection.Kind).Distinct().ToList() is [var kind])
            return GlobalStatisticsFor(kind.ToDialogKind());

        return openedFromScope is { } scope ? GlobalStatisticsFor(scope) : GlobalStatistics;
    }

    public static string DialogStatistics(string dialogId) => $"/dialogs/{dialogId}{StatisticsSegment}";
    public static string DialogLoading(string dialogId) => $"/dialogs/{dialogId}/loading";
    public static string ChannelLoading(string channelId) => $"/channels/{channelId}/loading";
    public static string ChannelStatistics(string channelId) => $"/channels/{channelId}{StatisticsSegment}";
    public static string DialogWrapped(string dialogId) => $"/dialogs/{dialogId}{WrappedSegment}";
    public static string DialogWrapped(string dialogId, int year) => string.Create(CultureInfo.InvariantCulture, $"{DialogWrapped(dialogId)}/{year}");

    public static string WithQueryOf(string route, string currentUri) => route + new Uri(currentUri).Query;
}
