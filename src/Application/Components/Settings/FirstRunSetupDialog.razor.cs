using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Settings;

public class FirstRunSetupDialogComponent : AppStateComponent
{
    [Inject]
    protected UserClaimsWriter ClaimsWriter { get; set; } = default!;

    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    [Inject]
    protected SessionZoneChange ZoneChange { get; set; } = default!;

    /// <summary>Not raised when a new regional format, or data read anew in a new zone, reloads the page instead.</summary>
    [Parameter]
    public EventCallback Completed { get; set; }

    // Built in OnInitialized, before the first render reads it.
    protected TimeAndFormatChoices Choices { get; private set; } = default!;

    protected LoadingOptions Loading => LoadingOptions.For(AppState.Services);

    protected bool KeepDownloadedData { get; set; }

    protected bool FetchWhoReacted { get; set; }

    protected bool IsSimpleView { get; set; } = true;

    /// <summary>The second step: the view, asked apart from the settings that decide how messages are counted.</summary>
    protected bool AsksView { get; private set; }

    protected string Title => AsksView ? StatisticsViewScale.SettingName : "Before your first statistics";

    protected void AskView() => AsksView = true;

    protected void BackToSettings() => AsksView = false;

    protected bool IsSaving { get; private set; }

    private string _initialCultureName = string.Empty;

    // The zone the sign-in read the data in, where its source carries none.
    private TimeZoneInfo _initialTimeZone = TimeZoneInfo.Utc;

    protected override StateTopic SubscribedTopics => StateTopic.None;

    protected override void OnInitialized()
    {
        base.OnInitialized();

        // The sign-in that created the session has just set the zone from the browser.
        var detectedZone = AppState.DefaultTimeZone;
        _initialTimeZone = detectedZone;
        _initialCultureName = AppState.UserPrincipal.RegionalFormatCulture?.Name ?? string.Empty;
        Choices = new TimeAndFormatChoices(detectedZone, _initialCultureName, AppState.StatisticsSettings.DayStartHour,
            CultureInfo.CurrentCulture)
        {
            DetectedTimeZoneId = detectedZone.Id,
        };
        KeepDownloadedData = AppState.Settings.HasFlag(UserSettings.EnableCaching);
        FetchWhoReacted = AppState.Settings.HasFlag(UserSettings.FetchReactionIdentities);
    }

    protected async Task ContinueAsync()
    {
        if (IsSaving)
            return;

        IsSaving = true;
        if (!await SavePreferenceAsync(SaveChoicesAsync, "the settings"))
            IsSaving = false;
    }

    private async Task SaveChoicesAsync()
    {
        var settings = AppState.Settings
            .With(UserSettings.EnableCaching, KeepDownloadedData)
            .With(UserSettings.FetchReactionIdentities, FetchWhoReacted)
            .With(UserSettings.SimpleView, IsSimpleView);
        var statisticsSettings = AppState.StatisticsSettings with { DayStartHour = Choices.DayStartHour };

        var dataChanged = Choices.TimeZone.Id != _initialTimeZone.Id
            && await ZoneChange.ReadDataInAsync(Choices.TimeZone);

        // The circuit reads them at once, so a write that fails puts the old ones back; the dialog keeps the choices.
        var (settingsBefore, statisticsSettingsBefore) = (AppState.Settings, AppState.StatisticsSettings);
        AppState.Settings = settings;
        AppState.StatisticsSettings = statisticsSettings;
        try
        {
            await ClaimsWriter.ReplaceClaimsAsync(new Dictionary<string, string?>
            {
                [CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(Choices.TimeZone),
                [CustomClaimTypes.RegionalFormat] = string.IsNullOrEmpty(Choices.CultureName) ? null : Choices.CultureName,
                [CustomClaimTypes.StatisticsSettings] = statisticsSettings.Serialize(),
                [CustomClaimTypes.UserSettings] = settings.ToClaimValue(),
            });
        }
        catch
        {
            (AppState.Settings, AppState.StatisticsSettings) = (settingsBefore, statisticsSettingsBefore);
            throw;
        }
        SessionManager.CompleteFirstSetup(AppState.SessionId);

        // Scouting has already cached the chat list, counts and photos; "off" must not leave them on disk.
        if (!KeepDownloadedData)
            await CacheStoreSelection.ClearAsync(AppState.Services.CacheService, UserSettings.CacheEverything);

        // A circuit fixes its culture when it connects, so a new format takes effect only on a fresh one; the chat
        // lists hold the ids and times of data read in the old zone, which only a fresh one reads anew.
        if (dataChanged || !string.Equals(Choices.CultureName, _initialCultureName, StringComparison.OrdinalIgnoreCase))
        {
            Navigation.Refresh(forceReload: true);
            return;
        }

        await Completed.InvokeAsync();
    }
}
