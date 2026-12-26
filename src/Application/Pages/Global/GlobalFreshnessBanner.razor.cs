using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using Serilog;

using System.Collections.ObjectModel;

namespace MultiMessengerAnalytics.Application.Pages.Global;

public class GlobalFreshnessBannerComponent : AppStateComponent
{
    protected const int StaleListCap = 15;

    private const string DownloadHint = "Downloads the new messages of these chats and summarizes them again.";

    private const string RereadHint = "Reads these chats again from the imported export and summarizes them again.";

    private const string EarlierSettings =
        "These chats were summarized under earlier statistics settings, another time zone or an earlier version of the app. ";

    private const string RecomputeFromCacheHint = EarlierSettings +
        "Recompute summarizes them again from the cached messages; a chat whose messages are not cached is downloaded again, " +
        "or removed from Global when it is no longer in your chat list.";

    private const string RecomputeFromExportHint = EarlierSettings + "Recompute summarizes them again from the imported export.";

    // An import's chats change only by a newer export.
    protected GlobalRunWording Wording => GlobalRunWording.Of(AppState.Services);

    protected string RefreshHint => Wording.Downloads ? DownloadHint : RereadHint;

    protected string RecomputeHint => Wording.Downloads ? RecomputeFromCacheHint : RecomputeFromExportHint;

    protected string NewMessagesTitle => Wording.Downloads ? "New messages:" : "Changed in the new export:";

    [Inject]
    protected IWorkflowOrchestrator Orchestrator { get; set; } = default!;

    [Parameter, EditorRequired] public GlobalFreshness Freshness { get; set; } = GlobalFreshness.Empty;

    [Parameter, EditorRequired] public DialogKind Scope { get; set; }

    /// <summary>The scope's chat names by dialog id: freshness verdicts carry only ids.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyDictionary<string, string> ChatNames { get; set; } =
        ReadOnlyDictionary<string, string>.Empty;

    // The page re-renders the banner with every verdict it computes.
    protected override StateTopic SubscribedTopics => StateTopic.None;

    protected IReadOnlyList<string> StaleDownloadNames { get; private set; } = [];

    protected IReadOnlyList<string> StaleRecomputeNames { get; private set; } = [];

    protected override void OnParametersSet()
    {
        StaleDownloadNames = ResolveStaleNames(Freshness.NeedsDownload);
        StaleRecomputeNames = ResolveStaleNames(Freshness.NeedsRecompute);
    }

    /// <summary>A summary that vanished mid-signal falls back to its raw id.</summary>
    private IReadOnlyList<string> ResolveStaleNames(IReadOnlyList<GlobalChatSelection> selections) =>
        [.. selections.Select(selection =>
            ChatNames.GetValueOrDefault(selection.Id?.Id ?? string.Empty, selection.Id?.Id ?? Placeholder.Missing))];

    protected Task RefreshAsync() =>
        Freshness.NeedsDownloadCount == 0
            ? Task.CompletedTask
            : StartAsync(Freshness.NeedsDownload, recomputeOnly: false);

    protected Task RecomputeAsync() =>
        Freshness.NeedsRecomputeCount == 0
            ? Task.CompletedTask
            : StartAsync(Freshness.NeedsRecompute, recomputeOnly: true);

    private async Task StartAsync(IReadOnlyList<GlobalChatSelection> selections, bool recomputeOnly)
    {
        try
        {
            await Orchestrator.StartGlobalLoadingAsync(AppState, selections, recomputeOnly, openedFromScope: Scope);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to start the global run from the freshness banner");
            await NotifyAsync(GlobalRunLabels.StartFailed, NotificationType.Error);
            return;
        }

        Navigation.NavigateTo(AppRoutes.GlobalLoadingFor(Scope));
    }
}
