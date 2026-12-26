using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>Sets the start markers itself (<see cref="ScopedAppState.MarkWorkflowStarted"/>,
/// <see cref="DialogResidency.MarkLoadStarted"/>), so no WorkflowCore type leaks into the UI.</summary>
public interface IWorkflowOrchestrator
{
    /// <summary>Once per circuit, and again after a failure (<see cref="ScopedAppState.DashboardFailure"/>).</summary>
    Task StartDashboardAsync(ScopedAppState appState);

    /// <summary>Once per circuit.</summary>
    Task StartDialogScoutingAsync(ScopedAppState appState);

    /// <summary>Once per circuit; independent of the dialog scout, so the Groups page need not wait for it.</summary>
    Task StartGroupScoutingAsync(ScopedAppState appState);

    /// <summary>Once per circuit; independent of the other scouts.</summary>
    Task StartChannelScoutingAsync(ScopedAppState appState);

    /// <summary>Also re-runs this circuit's scouts; false, without starting, while a refresh or scout runs.</summary>
    Task<bool> RefreshConversationsAsync(ScopedAppState appState);

    /// <summary>A no-op while the loaded snapshot is current; reloads from scratch on new messages and after a failed
    /// load (<see cref="DialogResidency.GetLoadFailure"/>).</summary>
    Task StartDialogLoadingAsync(ScopedAppState appState, string dialogId);

    /// <summary>Resolved from the dedicated channel collection so an equal-id group is never confused for it.</summary>
    Task StartChannelLoadingAsync(ScopedAppState appState, string channelId);

    /// <summary>False, without starting, while a run is active or for an empty selection.
    /// <paramref name="recomputeOnly"/> downloads again only the chats whose messages are not cached;
    /// <paramref name="openedFromScope"/> is the Global scope the finished run leads back to.</summary>
    Task<bool> StartGlobalLoadingAsync(
        ScopedAppState appState, IReadOnlyList<GlobalChatSelection> selections, bool recomputeOnly = false, DialogKind? openedFromScope = null);

    /// <summary>Cooperative: persisted summaries survive, and a later run resumes where this one stopped.</summary>
    void CancelGlobalLoading(ScopedAppState appState);
}
