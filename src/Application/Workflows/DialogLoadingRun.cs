using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>Steps bind to the conversation the run captured, never to circuit-wide state: WorkflowCore re-evaluates
/// bindings at each step, so a mid-load navigation would otherwise retarget the tail of an in-flight run.</summary>
public sealed class DialogLoadingRun : IAppStateData, IShowsProviderWaits
{
    // default! only for WorkflowCore's TData : new(); the orchestrator sets both for every real run.
    public ScopedAppState AppState { get; init; } = default!;
    public ConversationDescriptor Conversation { get; init; } = default!;
    public DialogId ResidencyKey => Conversation.ResidencyKey;

    /// <summary>Once this run has released the chunk scratch, the next load of the conversation may hold it.</summary>
    public bool HoldsMessageChunks { get; set; }

    public GroupPeople People { get; set; } = GroupPeople.None;

    /// <summary>The run's own until its analysis holds them: in the circuit's state a saved setting or the end of another
    /// load could clear them under it. Empty again then, as WorkflowCore keeps a finished run for a while.</summary>
    public IReadOnlyCollection<Message> Messages { get; set; } = [];

    /// <summary>Those the messages were assembled in.</summary>
    public ZoneTimeline Zones { get; set; } = ZoneTimeline.Utc;

    public void Fail(string reason)
    {
        Messages = [];
        if (HoldsMessageChunks)
        {
            AppState.Residency.ReleaseChunks(ResidencyKey);
            HoldsMessageChunks = false;
        }

        AppState.Residency.RecordLoadFailure(ResidencyKey, reason);
        AppState.Notifier.StateHasChangedSafe(StateTopic.DialogLoading);
    }

    public void BeginProviderWait(ProviderWait wait)
    {
        AppState.Residency.BeginProviderWait(ResidencyKey, wait);
        AppState.Notifier.StateHasChangedSafe(StateTopic.DialogLoading);
    }

    public void EndProviderWait()
    {
        AppState.Residency.EndProviderWait(ResidencyKey);
        AppState.Notifier.StateHasChangedSafe(StateTopic.DialogLoading);
    }
}
