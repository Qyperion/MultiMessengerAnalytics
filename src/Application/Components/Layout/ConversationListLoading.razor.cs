using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.Application.Components.Layout;

/// <summary>Stands where a page waits for the conversation list, and says so when the list does not come.</summary>
public class ConversationListLoadingComponent : AppStateComponent
{
    public const string FailureHeading = "Your chat list could not be loaded";

    [Inject]
    protected IWorkflowOrchestrator Orchestrator { get; set; } = default!;

    /// <summary>Shown while the list is still on its way.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override StateTopic SubscribedTopics => StateTopic.Session | StateTopic.DialogsList;

    protected Task RetryAsync() => Orchestrator.StartDashboardAsync(AppState);
}
