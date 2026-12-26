using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Components.Settings;

public class HideCommonWordsSwitchComponent : AppStateComponent
{
    protected const string Hint =
        "Pronouns, prepositions, conjunctions and other function words of each chat's languages, and numbers, stay out of " +
        "word clouds, top words and top-word records; word counts keep them. One choice for every chat.";

    [Inject]
    protected UserClaimsWriter ClaimsWriter { get; set; } = default!;

    [Parameter]
    public EventCallback Changed { get; set; }

    protected bool HideCommonWords => !AppState.Settings.HasFlag(UserSettings.ShowCommonWords);

    protected override StateTopic SubscribedTopics => StateTopic.Settings;

    protected async Task OnHideCommonWordsChanged(bool hide)
    {
        if (!await SavePreferenceAsync(() => ClaimsWriter.SetSettingAsync(UserSettings.ShowCommonWords, !hide), "the setting"))
            return;

        // Presentation only: the open statistics pages re-read the flag without recomputing an analysis.
        AppState.Notifier.StateHasChangedSafe(StateTopic.Statistics);
        await Changed.InvokeAsync();
    }
}
