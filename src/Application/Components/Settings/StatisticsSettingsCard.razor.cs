using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Components.Settings;

/// <summary>A domain knob drops the cached analyses, a presentation one only re-renders them.</summary>
public class StatisticsSettingsCardComponent : AppStateComponent
{
    [Inject]
    protected StatisticsSettingsSaver StatisticsSettingsSaver { get; set; } = default!;

    /// <summary>Raised before the reset, so the page's time card shows the default day start with it.</summary>
    [Parameter]
    public EventCallback Resetting { get; set; }

    [Parameter]
    public EventCallback CommonWordsChanged { get; set; }

    protected bool OffersBots => AppState.Services.Offers(ConversationKinds.Bots);

    protected bool OffersChannels => AppState.Services.Offers(ConversationKinds.Channels);

    // Reach, view floor and counter refresh mean nothing to a provider without views.
    protected bool ShowsPostCounterSettings => AppState.Services.Tells(ProviderData.PostCounters);

    // Bursts are chained by gaps of seconds, which a source stamping its messages to the minute does not know.
    protected bool ShowsRapidFireSettings => AppState.Services.Tells(ProviderData.Seconds);

    // Without post counters the Posts tab keeps only the ranking by reactions.
    protected string TopPostsHint => ShowsPostCounterSettings
        ? "How many posts each channel post-performance ranking (most viewed / forwarded / reacted / commented) keeps."
        : "How many posts the reactions ranking keeps.";

    protected override StateTopic SubscribedTopics => StateTopic.Settings;

    private const string TheStatisticsSettings = "the statistics settings";

    protected Task OnStatisticsSettingChanged(Func<StatisticsSettings, StatisticsSettings> update) => SavePreferenceAsync(async () =>
    {
        await StatisticsSettingsSaver.SaveAsync(update);
        await NotifySavedAsync();
    }, TheStatisticsSettings);

    protected Task SaveSettingWithoutRecompute(Func<StatisticsSettings, StatisticsSettings> update) => SavePreferenceAsync(async () =>
    {
        await StatisticsSettingsSaver.SaveWithoutRecomputeAsync(update);
        await NotifySavedAsync();
    }, TheStatisticsSettings);

    // A plain integer, never grouped, as the field's own Min and Max.
    protected static string RangeHint(int min, int max) => $"({min}–{max})";

    protected const string ResetConfirmation =
        "Reset every statistics setting to its default, the day start included, and hide common words again?";

    protected async Task ResetStatisticsSettings()
    {
        await Resetting.InvokeAsync();
        await SavePreferenceAsync(async () =>
        {
            await StatisticsSettingsSaver.ResetAsync();
            await NotifySavedAsync();
        }, TheStatisticsSettings);
    }

    private Task NotifySavedAsync() => NotifyAsync(StatisticsSettingsSaver.SavedMessage, AntDesign.NotificationType.Success);
}
