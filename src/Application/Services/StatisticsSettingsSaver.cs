using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Services;

public sealed class StatisticsSettingsSaver(UserClaimsWriter claimsWriter, ScopedAppState appState)
{
    public const string SavedMessage = "Statistics settings saved.";

    public Task SaveAsync(Func<StatisticsSettings, StatisticsSettings> update) => SaveAsync(update, recompute: true);

    // For knobs outside StatisticsConfiguration (top-K, Global floors, exclude-bots, channel refresh limits): they
    // apply on render, merge or the next load, so the cached analyses stay valid.
    public Task SaveWithoutRecomputeAsync(Func<StatisticsSettings, StatisticsSettings> update) =>
        SaveAsync(update, recompute: false);

    public async Task<bool> SaveDayStartHourAsync(int dayStartHour)
    {
        if (dayStartHour == appState.StatisticsSettings.DayStartHour)
            return false;

        await SaveAsync(settings => settings with { DayStartHour = dayStartHour }).ConfigureAwait(false);
        return true;
    }

    /// <summary>Hides common words too: their switch sits among the statistics settings.</summary>
    public Task ResetAsync() => SaveOrPutBackAsync(async () =>
    {
        appState.StatisticsSettings = StatisticsSettings.Default;
        await claimsWriter.SetSettingAsync(UserSettings.ShowCommonWords, false).ConfigureAwait(true);
        await SaveCurrentAsync(recompute: true).ConfigureAwait(false);
    });

    private Task SaveAsync(Func<StatisticsSettings, StatisticsSettings> update, bool recompute) => SaveOrPutBackAsync(() =>
    {
        appState.StatisticsSettings = update(appState.StatisticsSettings);
        return SaveCurrentAsync(recompute);
    });

    // The circuit reads the new settings at once, so a write that fails puts the old ones back.
    private async Task SaveOrPutBackAsync(Func<Task> save)
    {
        var before = appState.StatisticsSettings;
        try
        {
            await save().ConfigureAwait(true);
        }
        catch
        {
            appState.StatisticsSettings = before;
            throw;
        }
    }

    private async Task SaveCurrentAsync(bool recompute)
    {
        await claimsWriter.ReplaceClaimAsync(CustomClaimTypes.StatisticsSettings, appState.StatisticsSettings.Serialize()).ConfigureAwait(true);

        if (recompute)
            appState.Residency.ClearCalculatedStatistics();

        appState.Notifier.StateHasChangedSafe(StateTopic.Statistics);
    }
}
