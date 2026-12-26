using MultiMessengerAnalytics.Application.Workflows.Steps;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

/// <summary><see cref="WorkflowRetryHelper.DelayAsync"/> is process-wide, so a class joins this collection when a call in
/// its tests fails in a way worth another try (<see cref="WorkflowRetryHelper.IsTransient"/>) or when it swaps the delay;
/// one that swaps in its own delegate puts <see cref="Skip"/> back.</summary>
public sealed class NoRetryDelay : IDisposable
{
    public const string Collection = "WorkflowRetryHelper delay seam";

    public NoRetryDelay() => WorkflowRetryHelper.DelayAsync = Skip;

    public static Task Skip(TimeSpan delay, CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose() => WorkflowRetryHelper.DelayAsync = Task.Delay;
}

[CollectionDefinition(NoRetryDelay.Collection)]
public sealed class NoRetryDelayCollection : ICollectionFixture<NoRetryDelay>;
