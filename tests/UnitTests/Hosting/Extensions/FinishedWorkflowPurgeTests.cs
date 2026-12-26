using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Hosting.Extensions;

using WorkflowCore.Interface;
using WorkflowCore.Models;
using WorkflowCore.Services;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

public class FinishedWorkflowPurgeTests
{
    [Fact]
    public async Task PurgeFinishedWorkflows_DropsInstancesFinishedBeforeTheCutoff_AndKeepsTheRest()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var services = new ServiceCollection().AddWorkflow().BuildServiceProvider();
        var memory = services.GetRequiredService<ISingletonMemoryProvider>();
        var cutoff = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

        var completedEarly = await memory.CreateNewWorkflow(Instance(WorkflowStatus.Complete, cutoff.AddMinutes(-1)), cancellationToken);
        var terminatedEarly = await memory.CreateNewWorkflow(Instance(WorkflowStatus.Terminated, cutoff.AddMinutes(-1)), cancellationToken);
        var completedLate = await memory.CreateNewWorkflow(Instance(WorkflowStatus.Complete, cutoff.AddMinutes(1)), cancellationToken);
        var running = await memory.CreateNewWorkflow(Instance(WorkflowStatus.Runnable, completeTime: null), cancellationToken);

        // Act
        SharedServiceExtensions.PurgeFinishedWorkflows((IWorkflowPurger)memory, cutoff);

        // Assert
        var remaining = await memory.GetWorkflowInstances([completedEarly, terminatedEarly, completedLate, running], cancellationToken);
        remaining.Select(instance => instance.Id).Should().BeEquivalentTo([completedLate, running]);
    }

    private static WorkflowInstance Instance(WorkflowStatus status, DateTime? completeTime) => new()
    {
        WorkflowDefinitionId = "test",
        Version = 1,
        Status = status,
        CreateTime = new DateTime(2026, 11, 1, 11, 0, 0, DateTimeKind.Utc),
        CompleteTime = completeTime,
    };
}
