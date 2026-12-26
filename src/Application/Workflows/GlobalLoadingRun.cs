using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>Configuration, zones and basis are captured once at start, so a mid-run settings change cannot split
/// the run across two fingerprints. Only the workflow writes the <c>Current*</c> cursor.</summary>
public sealed class GlobalLoadingRun : IAppStateData, IShowsProviderWaits
{
    // default! only for WorkflowCore's TData : new(); the orchestrator sets these for every real run.
    public ScopedAppState AppState { get; init; } = default!;
    public IGlobalSummaryStore SummaryStore { get; init; } = default!;
    public IReadOnlyList<GlobalChatSelection> Selections { get; init; } = [];

    /// <summary>Re-summarizes stale summaries only; chats without one are left to a regular run.</summary>
    public bool RecomputeOnly { get; init; }

    public StatisticsConfiguration Configuration { get; init; } = default!;
    public ZoneTimeline Zones { get; init; } = default!;
    public SummaryBasis Basis { get; init; }
    public GlobalLoadingProgress Progress { get; init; } = default!;

    public int CurrentIndex { get; set; }
    public ConversationDescriptor? CurrentConversation { get; set; }
    public GlobalChatRoute CurrentRoute { get; set; }

    /// <summary>The conversation lists hold the chat no more — left, deleted, or gone on under another id — so
    /// <see cref="CurrentConversation"/> and <see cref="CurrentPeople"/> come from its summary, and the messenger is not
    /// asked about it.</summary>
    public bool IsCurrentUnlisted { get; set; }
    public GlobalChatOutcome? CurrentOutcome { get; set; }
    public GroupPeople CurrentPeople { get; set; } = GroupPeople.None;

    /// <summary>Stamped on the summary unless the count probe's cursor is newer (<see cref="Steps.SummarizeChatStep.NewestCursor"/>).
    /// Date is in the user's zone.</summary>
    public string? CurrentScoutedLastMessageId { get; set; }
    public DateTime? CurrentScoutedLastMessageDate { get; set; }
    public string? CurrentScoutedContentStamp { get; set; }

    /// <summary>A real property: workflow bindings are expression trees, which cannot use extension members.</summary>
    public DialogId? CurrentResidencyKey => CurrentConversation?.ResidencyKey;

    /// <summary>Set by the failure-reason middleware before the failing child is marked Terminated.</summary>
    public string? CurrentFailureReason { get; set; }

    /// <summary>A session the messenger ended stops the run: every chat after would fail the same way.</summary>
    public bool HasPendingChats => CurrentIndex < Selections.Count && !Progress.CancellationRequested && !AppState.Services.SessionEnded;

    public CancellationToken StopToken => Progress.StopToken;

    public void BeginProviderWait(ProviderWait wait)
    {
        Progress.BeginProviderWait(wait);
        AppState.Notifier.StateHasChangedSafe(StateTopic.GlobalLoading);
    }

    public void EndProviderWait()
    {
        Progress.EndProviderWait();
        AppState.Notifier.StateHasChangedSafe(StateTopic.GlobalLoading);
    }
}
