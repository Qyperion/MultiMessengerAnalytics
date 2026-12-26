using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Components.Settings;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages;

public class SettingsComponent : AppStateComponent
{
    [Inject]
    protected UserClaimsWriter ClaimsWriter { get; set; } = default!;

    [Inject]
    protected StatisticsSettingsSaver StatisticsSettingsSaver { get; set; } = default!;

    [Inject]
    protected SessionZoneChange ZoneChange { get; set; } = default!;

    protected bool EasterEggVideoActivated { get; set; }

    protected override StateTopic SubscribedTopics => StateTopic.Settings | StateTopic.Session;

    // Built in OnInitialized, before the first render reads it.
    protected TimeAndFormatChoices TimeAndFormat { get; private set; } = default!;

    private string SavedCultureName => AppState.UserPrincipal?.RegionalFormatCulture?.Name ?? string.Empty;

    protected override void OnInitialized()
    {
        base.OnInitialized();
        TimeAndFormat = SavedTimeAndFormat(detectedTimeZoneId: null);
    }

    private TimeAndFormatChoices SavedTimeAndFormat(string? detectedTimeZoneId) =>
        new(AppState.DefaultTimeZone, SavedCultureName, AppState.StatisticsSettings.DayStartHour, CultureInfo.CurrentCulture)
        {
            ZonePeriods = new ZonePeriodChoices(AppState.ZoneTimeline.Periods),
            DetectedTimeZoneId = detectedTimeZoneId,
        };

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        TimeAndFormat.DetectedTimeZoneId = (await BrowserTimeZoneAsync()).Id;
        StateHasChanged();
    }

    protected LoadingOptions Loading => LoadingOptions.For(AppState.Services);

    protected const string LoadingExtrasTitle = "Loading page extras";

    protected const string DebugTabTitle = "Show Debug tab on the statistics page";

    protected const string DiagnosticsTitle = "Show diagnostics";

    protected string LoadingExtrasDescription =>
        "An easter egg, not a feature: a second, larger GIF and a music player on the " +
        (AppState.Services.Offers(ConversationKinds.Channels) ? "chat, channel and global-run" : "chat and global-run") +
        " loading pages. The music starts only when you switch it on there.";

    protected string DebugTabDescription =>
        "Adds a Debug tab to the statistics of every " +
        (AppState.Services.Offers(ConversationKinds.Channels) ? "chat and channel" : "chat") +
        " in the Full view: each message as the statistics read it — words, sentences, emoji, links — for checking a figure by hand.";

    private string Messenger => AppState.Services.MessengerName;

    protected string DiagnosticsDescription => AppState.Services.Has(ProviderCapabilities.RemoteHistory)
        ? $"Adds Diagnostics to the menu: {Messenger} API calls, background workflows and the raw cache — for troubleshooting."
        : "Adds Diagnostics to the menu: background workflows and the raw cache — for troubleshooting.";

    protected string ResetLabel => Loading.Any
        ? "Reset loading, appearance and advanced options"
        : "Reset appearance and advanced options";

    protected string ResetDescription
    {
        get
        {
            List<string> turnedOn = [Quoted(DiagnosticsTitle)];
            if (Loading.KeepsDownloadedData)
                turnedOn.Insert(0, $"{Quoted(LoadingRowsComponent.KeepDownloadedDataTitle)} and every part it keeps");

            List<string> turnedOff = [Quoted(LoadingExtrasTitle), Quoted(DebugTabTitle)];
            if (Loading.FindsWhoReacted)
                turnedOff.Insert(0, Quoted(LoadingRowsComponent.FindWhoReactedTitle));

            return $"Turns {TextList.JoinWithAnd(turnedOn)} back on, and {TextList.JoinWithAnd(turnedOff)} off. " +
                   "Time zone, regional format, statistics view and statistics settings stay.";

            static string Quoted(string title) => $"“{title}”";
        }
    }

    protected bool Get(UserSettings flag)
    {
        return AppState.Settings.HasFlag(flag);
    }

    private const string TheSetting = "the setting";

    protected Task Set(UserSettings flag, bool value) => SavePreferenceAsync(() => SetAsync(flag, value), TheSetting);

    private async Task SetAsync(UserSettings flag, bool value)
    {
        await ClaimsWriter.SetSettingAsync(flag, value);
        await NotifySettingsSaved();

        if (UserSettings.CacheEverything.HasFlag(flag) && !value)
            await ClearCacheStorage(flag);
    }

    protected sealed record CachePart(UserSettings Flag, string Name, string Description);

    protected IReadOnlyList<CachePart> CacheParts =>
    [
        new(UserSettings.CacheBasicUserInfo, "Your profile",
            $"Your name, username and phone on Home. Off: asked from {Messenger} at every start."),
        new(UserSettings.CacheConversationsList, "Chat list",
            $"Private chats, bots, groups and channels with their names. Off: fetched from {Messenger} again at every start."),
        new(UserSettings.CachePhotos, "Photos",
            $"Chat and member photos, and small pictures of the stickers, photos, videos and GIFs in messages. Off: downloaded " +
            $"from {Messenger} again at every start."),
        new(UserSettings.CacheMessagesCount, "Message counts",
            $"How many messages each chat has, for the chat lists and the Global loading estimate. Off: asked from {Messenger} " +
            "for every chat each time a list loads."),
        new(UserSettings.CacheMessages, "Messages",
            "The messages themselves, so reopening a chat downloads only what is new. Off: the whole history again on " +
            "every opening."),
    ];

    // Leaves out what other pages remember and the common-words switch, which the statistics reset covers.
    private const UserSettings CardSwitches = UserSettings.CacheEverything | UserSettings.ShowLoadingExtras |
                                              UserSettings.ShowDebugTab | UserSettings.ShowDiagnostics |
                                              UserSettings.FetchReactionIdentities;

    protected Task ResetLoadingAppearanceAndAdvanced() => SavePreferenceAsync(async () =>
    {
        await ClaimsWriter.SetSettingsAsync((AppState.Settings & ~CardSwitches) | (UserSettings.Default & CardSwitches));
        await NotifySettingsSaved();
    }, "the settings");

    protected Task SaveDayStartHour() => SaveTimeAndFormatAsync(async () =>
    {
        if (await StatisticsSettingsSaver.SaveDayStartHourAsync(TimeAndFormat.DayStartHour))
            await NotifyStatisticsSettingsSaved();
    }, "the day start");

    // A choice whose save failed goes back to the saved one, so the rows never show as saved what was not.
    private async Task SaveTimeAndFormatAsync(Func<Task> save, string what)
    {
        if (!await SavePreferenceAsync(save, what))
            TimeAndFormat = SavedTimeAndFormat(TimeAndFormat.DetectedTimeZoneId);
    }

    protected void ShowDefaultDayStart() => TimeAndFormat.DayStartHour = StatisticsSettings.Default.DayStartHour;

    private Task NotifyStatisticsSettingsSaved() =>
        NotifyAsync(StatisticsSettingsSaver.SavedMessage, AntDesign.NotificationType.Success);

    protected Task ToggleCaching(bool isEnabled) => SavePreferenceAsync(async () =>
    {
        await SetAsync(UserSettings.EnableCaching, isEnabled);
        if (!isEnabled)
            await ClearCacheStorage(UserSettings.CacheEverything);
    }, TheSetting);

    // Skips the persisted analytics stores, which this page never clears.
    private Task ClearCacheStorage(UserSettings flags) => CacheStoreSelection.ClearAsync(AppState.Services.CacheService, flags);

    private const string SettingsSavedNotificationKey = "settings-saved";

    // One note for a run of edits: every finished row saves.
    private const string ZonePeriodsSavedNotificationKey = "zone-periods-saved";

    protected Task NotifySettingsSaved() =>
        NotifyAsync("Settings saved.", AntDesign.NotificationType.Success, key: SettingsSavedNotificationKey);

    protected async Task SaveTimeZone()
    {
        var timeZone = TimeAndFormat.TimeZone;
        if (timeZone.Id == AppState.DefaultTimeZone.Id)
            return;

        await SaveTimeAndFormatAsync(async () =>
        {
            var dataChanged = await ZoneChange.ReadDataInAsync(timeZone);
            await ClaimsWriter.ReplaceClaimAsync(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(timeZone));

            // The zone shifts every message timestamp, so loaded messages and statistics are stale.
            AppState.Residency.ClearCalculatedStatistics();

            // The chat lists hold the ids and times read in the old zone too, and only a fresh circuit reads them anew.
            if (dataChanged)
            {
                Navigation.Refresh(forceReload: true);
                return;
            }

            AppState.Notifier.StateHasChangedSafe(StateTopic.Statistics);
            await NotifyAsync("Time zone saved. Reopen a chat to recalculate it in the new time zone.", AntDesign.NotificationType.Success);
        }, "the time zone");
    }

    /// <summary>Rows that fail the check say why themselves, and nothing is saved until none does.</summary>
    protected async Task SaveZonePeriods()
    {
        if (TimeAndFormat.ZonePeriods?.Check() is not { } periods)
            return;

        var value = ZonePeriodsClaim.ValueOf(periods);
        if (value == ZonePeriodsClaim.ValueOf(AppState.ZoneTimeline.Periods))
            return;

        await SaveTimeAndFormatAsync(async () =>
        {
            // A file without zones stays read in the time zone above, so the provider's data is left alone.
            await ClaimsWriter.ReplaceClaimAsync(CustomClaimTypes.ZonePeriods, value);

            // A period shifts the timestamps of its days, so loaded messages and statistics are stale.
            AppState.Residency.ClearCalculatedStatistics();
            AppState.Notifier.StateHasChangedSafe(StateTopic.Statistics);
            await NotifyAsync("Zone periods saved. Reopen a chat to recalculate it with them.", AntDesign.NotificationType.Success,
                key: ZonePeriodsSavedNotificationKey);
        }, "the zone periods");
    }

    protected async Task SaveRegionalFormat()
    {
        var cultureName = TimeAndFormat.CultureName;

        if (string.Equals(SavedCultureName, cultureName, StringComparison.OrdinalIgnoreCase))
            return;

        await SaveTimeAndFormatAsync(async () =>
        {
            await ClaimsWriter.ReplaceClaimAsync(CustomClaimTypes.RegionalFormat,
                string.IsNullOrEmpty(cultureName) ? null : cultureName);

            // A circuit fixes its culture when it connects; the reload carries the updated JWT cookie.
            Navigation.Refresh(forceReload: true);
        }, "the regional format");
    }

    protected void CloseVideo()
    {
        EasterEggVideoActivated = false;
    }
}
