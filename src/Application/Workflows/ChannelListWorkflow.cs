using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;

using WorkflowCore.Interface;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>Separate from the private and group scouts, so the Channels page never waits behind them.</summary>
public class ChannelListWorkflow : IWorkflow<ScopedAppState>
{
    public const string WorkflowId = "ChannelList";
    public string Id => WorkflowId;
    public int Version => 1;

    public void Build(IWorkflowBuilder<ScopedAppState> builder)
    {
        builder
            .WaitFor(nameof(MainDashboardWorkflow), data => data.CircuitId, data => data.CreationTime)
            .Then<BatchChannelScoutingStep>().WithAppState()
            .ThenRefresh(StateTopic.Scouting);
    }
}
