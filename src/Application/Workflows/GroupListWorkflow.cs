using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;

using WorkflowCore.Interface;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>Separate from the private scout, so the Groups page never waits behind the larger private list.</summary>
public class GroupListWorkflow : IWorkflow<ScopedAppState>
{
    public const string WorkflowId = "GroupList";
    public string Id => WorkflowId;
    public int Version => 1;

    public void Build(IWorkflowBuilder<ScopedAppState> builder)
    {
        builder
            .WaitFor(nameof(MainDashboardWorkflow), data => data.CircuitId, data => data.CreationTime)
            .Then<BatchGroupScoutingStep>().WithAppState()
            .ThenRefresh(StateTopic.Scouting);
    }
}
