using AntDesign.ProLayout;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Serilog;

namespace MultiMessengerAnalytics.Application.Shared;

public class MainLayoutComponent : LayoutBasicComponent, IDisposable
{
    /// <summary>Drawn right before BackTop: a page puts a <c>.app-no-back-top</c> mark here to hide it.</summary>
    public const string BackTopSection = "back-top";

    protected MenuDataItem[] MenuData { get; private set; } = [];

    private EventHandler<CircuitNotifier, StateTopic>? _menuStateChangedHandler;

    [Inject]
    private IDataProviderLocator ProviderLocator { get; set; } = default!;

    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    [Inject]
    private IWorkflowOrchestrator Orchestrator { get; set; } = default!;

    [Inject]
    private IServiceScopeFactory CacheScopeFactory { get; set; } = default!;

    [Inject]
    private ISessionManager SessionManager { get; set; } = default!;

    [Inject]
    private IReadOnlyCollection<IConversationProviderInfo> ConversationProviderInfos { get; set; } = default!;

    [Inject]
    private DemoMode DemoMode { get; set; } = default!;

    protected bool IsFooterHidden { get; private set; }
    protected bool IsSidebarHidden { get; private set; }
    protected bool IsSettingDrawerShown { get; private set; }
    protected bool IsFirstRunSetupShown { get; private set; }

    protected override async Task OnInitializedAsync()
    {
        await InitializeSessionAsync();

        // The conversation lists arrive later on worker threads; the menu rebuilds when they land.
        _menuStateChangedHandler = OnMenuStateChanged;
        AppState.Notifier.StateChanged += _menuStateChangedHandler;

        MenuData = GenerateMenu();

        // On the first render the menu's own link selects the item whose page is open and unfolds its submenu; a key
        // passed before it would select the item first and leave the submenu folded.
        _menuPath = PathOf(Navigation.Uri);
        if (!MenuKeys.IsItemPage(_menuPath))
            SelectMenuItem();
    }

    private void OnMenuStateChanged(CircuitNotifier sender, StateTopic topic)
    {
        if ((topic & (StateTopic.Session | StateTopic.DialogsList | StateTopic.Settings)) == StateTopic.None)
            return;

        // InvokeAsync, so the MenuData mutation never races renders from the announcing worker thread.
        _ = SafeStateUpdaterHelper.RunSafe(InvokeAsync, () =>
        {
            MenuData = GenerateMenu();
            SelectMenuItem();
            StateHasChanged();
        }, GetType());
    }

    /// <summary>A new array every time: the menu re-applies the keys only when the parameter changes, and its own links
    /// drop the highlight when the address leaves an item's path.</summary>
    protected string[] SelectedMenuKeys { get; private set; } = [];

    private string? _menuPath;

    private void SelectMenuItem()
    {
        _menuPath = PathOf(Navigation.Uri);
        SelectedMenuKeys = MenuKeys.ActiveOf(_menuPath, ConversationOf) is { } key ? [key] : [];
    }

    private ConversationDescriptor? ConversationOf(string dialogId) =>
        AppState.AllConversations.FirstOrDefault(conversation => conversation.Id == dialogId);

    private static string PathOf(string location) =>
        Uri.TryCreate(location, UriKind.Absolute, out var absolute) ? absolute.AbsolutePath : location;

    private async Task InitializeSessionAsync()
    {
        UpdateChromeVisibility(Navigation.Uri);
        Navigation.LocationChanged += OnLocationChanged;

        // Checking authentication first prevents a NullReferenceException during SSR.
        var authState = await AuthStateTask;
        var isAuthenticated = authState.User.Identity?.IsAuthenticated == true;

        if (!isAuthenticated)
            return;

        // A mid-sign-in JWT passes [Authorize], but its provider session has no auth bytes yet: every data call would
        // spin or throw.
        if (SessionManager.IsSignInUnfinished(authState.User))
        {
            Navigation.NavigateTo(AppRoutes.Login, forceLoad: true);
            return;
        }

        await FillWrapper();

        // Past the isAuthenticated guard, so the principal and its session/provider claims are set.
        TakePreferences((await GetUser())!);
        AppState.SessionId = AppState.UserPrincipal.SessionId!;

        AppState.Services.DataProvider = await GetDataProvider(AppState.UserPrincipal.SessionId!, AppState.UserPrincipal.DataProvider!);

        if (AppState.Services.DataProvider is null)
            return; // Navigation to logout occurred

        AppState.Services.DataEndsAtUtc = SessionManager.GetSession(AppState.SessionId)?.DataEndsAt;
        AppState.Services.ChatsEndApart = ConversationProviderInfos.ImportGuideOf(AppState.UserPrincipal.DataProvider)?.TakesSeveralFiles == true;

        AppState.Services.CacheService = SessionScopedCacheService.Create(CacheScopeFactory, AppState.UserPrincipal, AppState.SessionId);

        // Prerender has its own ScopedAppState: starting there too runs two scouts.
        if (!IsPrerendering)
        {
            ReadSessionPreferences();
            await Orchestrator.StartDashboardAsync(AppState);
        }
    }

    // The sign-in state stays as it was when the circuit connected, while this layout is built anew after every page with a
    // layout of its own: what the circuit saved in between is only in the circuit.
    private void TakePreferences(UserPrincipal signedIn)
    {
        if (AppState.UserPrincipal?.SessionId == signedIn.SessionId)
            return;

        AppState.UserPrincipal = signedIn;
        AppState.Settings = signedIn.Settings;
        AppState.StatisticsSettings = StatisticsSettings.Parse(signedIn.StatisticsSettingsJson);
    }

    private void ReadSessionPreferences()
    {
        if (SessionManager.GetSession(AppState.SessionId) is not { } session)
            return;

        // A session saved before its record kept preferences still has them only in this JWT.
        if (session.Preferences.Count == 0)
            SessionManager.SavePreferences(AppState.SessionId, AppState.UserPrincipal.Claims);

        IsFirstRunSetupShown = session.AwaitsFirstSetup;
    }

    protected void OnFirstRunSetupCompleted() => IsFirstRunSetupShown = false;

    // A tab flip changes only the query; re-rendering the layout for it would cost every flip a pass over the menu.
    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (PathOf(e.Location).Equals(_menuPath, StringComparison.OrdinalIgnoreCase))
            return;

        UpdateChromeVisibility(e.Location);
        _ = InvokeAsync(SelectMenuItemAfterMenuLinksAsync);
    }

    // The menu's links react to the same event after this handler and deselect an item whose path was left; the yield
    // lets them run first, so the computed item wins.
    private async Task SelectMenuItemAfterMenuLinksAsync()
    {
        await Task.Yield();
        SelectMenuItem();
        StateHasChanged();
    }

    private void UpdateChromeVisibility(string location)
    {
        var path = PathOf(location);

        var isWrapped = path.Contains(AppRoutes.WrappedSegment, StringComparison.OrdinalIgnoreCase);
        IsFooterHidden = isWrapped
            || path.Contains(AppRoutes.StatisticsSegment, StringComparison.OrdinalIgnoreCase);
        IsSidebarHidden = isWrapped;
        // The ProLayout drawer's floating handle covers the right edge of every page, so it lives on Settings only.
        IsSettingDrawerShown = path.TrimEnd('/').Equals(AppRoutes.Settings, StringComparison.OrdinalIgnoreCase);
    }

    protected string? BuildChromeClass()
    {
        var parts = new List<string>();
        if (IsFooterHidden) parts.Add("app-no-footer");
        if (IsSidebarHidden) parts.Add("app-no-sidebar");
        return parts.Count == 0 ? null : string.Join(' ', parts);
    }

    private MenuDataItem[] GenerateMenu() =>
        AppMenu.Build(AppState.Settings.HasFlag(UserSettings.ShowDiagnostics),
            AppState.Services.Has(ProviderCapabilities.RemoteHistory) ? AppState.Services.MessengerName : null,
            AppState.Services.Offers,
            DemoMode.IsOn);

    public void Dispose()
    {
        Navigation.LocationChanged -= OnLocationChanged;
        if (_menuStateChangedHandler is not null)
            AppState.Notifier.StateChanged -= _menuStateChangedHandler;
    }

    private async Task<IDataProvider?> GetDataProvider(string sessionId, string dataProviderName)
    {
        try
        {
            return await ProviderLocator.Locate(sessionId, dataProviderName);
        }
        catch (SessionCorruptedException)
        {
            SignOutTo(AppRoutes.LogoutAfterNotOpened(sessionId));
            return null;
        }
        catch (OperationCanceledException)
        {
            // The host is stopping and takes this circuit with it: no sign-out.
            return null;
        }
        catch (Exception ex) when (ConnectivityFault.IsTransient(ex))
        {
            Log.Warning(ex, "The connection dropped while data provider '{ProviderName}' was opening", dataProviderName);
            SignOutTo(AppRoutes.LogoutAfterDroppedConnection(sessionId));
            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to create data provider '{ProviderName}'", dataProviderName);
            SignOutTo(AppRoutes.Logout);
            return null;
        }
    }

    private void SignOutTo(string logoutRoute)
    {
        // forceLoad avoids a NavigationException during render.
        try
        {
            Navigation.NavigateTo(logoutRoute, forceLoad: true);
        }
        catch (NavigationException)
        {
            // Expected in Blazor Server during component initialization.
        }
    }
}
