using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class RecordingOrchestrator : IWorkflowOrchestrator
{
    public int RefreshConversationsCalls { get; private set; }
    public IReadOnlyList<string> StartedDialogs => _startedDialogs;
    public int StartDialogLoadingCalls => _startedDialogs.Count;
    public int StartChannelLoadingCalls { get; private set; }
    public int StartDashboardCalls { get; private set; }

    private readonly List<string> _startedDialogs = [];

    public Task DialogLoadingStart { get; set; } = Task.CompletedTask;
    public Task ChannelLoadingStart { get; init; } = Task.CompletedTask;

    public bool RefusesRefresh { get; init; }

    public Task<bool> RefreshConversationsAsync(ScopedAppState appState)
    {
        RefreshConversationsCalls++;
        return Task.FromResult(!RefusesRefresh);
    }

    public Task StartDialogLoadingAsync(ScopedAppState appState, string dialogId)
    {
        _startedDialogs.Add(dialogId);
        appState.Residency.MarkLoadStarted(dialogId);
        return DialogLoadingStart;
    }

    public Task StartChannelLoadingAsync(ScopedAppState appState, string channelId)
    {
        StartChannelLoadingCalls++;
        appState.Residency.MarkLoadStarted(ResidencyKeys.ForChannel(channelId));
        return ChannelLoadingStart;
    }

    public Task StartDashboardAsync(ScopedAppState appState)
    {
        StartDashboardCalls++;
        return Task.CompletedTask;
    }

    public Task StartDialogScoutingAsync(ScopedAppState appState) => Task.CompletedTask;
    public Task StartGroupScoutingAsync(ScopedAppState appState) => Task.CompletedTask;
    public Task StartChannelScoutingAsync(ScopedAppState appState) => Task.CompletedTask;

    public Task<bool> StartGlobalLoadingAsync(
        ScopedAppState appState, IReadOnlyList<GlobalChatSelection> selections, bool recomputeOnly = false, DialogKind? openedFromScope = null)
        => Task.FromResult(false);

    public void CancelGlobalLoading(ScopedAppState appState)
    {
    }
}
