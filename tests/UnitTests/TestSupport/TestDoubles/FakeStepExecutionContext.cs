using MultiMessengerAnalytics.Application.Models.Circuit;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class FakeStepExecutionContext : IStepExecutionContext
{
    public FakeStepExecutionContext(ScopedAppState? appState = null, CancellationToken cancellationToken = default)
    {
        Workflow = new WorkflowInstance
        {
            Data = appState,
            WorkflowDefinitionId = "unit-test-workflow",
        };
        CancellationToken = cancellationToken;
    }

    public object? Item { get; set; }
    public ExecutionPointer ExecutionPointer { get; set; } = new();
    public object? PersistenceData { get; set; }
    public WorkflowStep Step { get; set; } = null!;
    public WorkflowInstance Workflow { get; set; }
    public CancellationToken CancellationToken { get; set; }
}
