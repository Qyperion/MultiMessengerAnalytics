using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using WorkflowCore.Interface;
using WorkflowCore.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

internal sealed class WorkflowTestHost : IDisposable
{
    // A run finishes in well under a second; the ceiling only guards against a CPU-starved full suite.
    private static readonly TimeSpan WaitCeiling = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(25);

    private readonly ServiceProvider _services;
    private readonly List<string> _stepErrors = [];

    private WorkflowTestHost(ServiceProvider services, TimeSpan stepErrorReportDelay)
    {
        _services = services;
        Host = services.GetRequiredService<IWorkflowHost>();
        Persistence = services.GetRequiredService<IPersistenceProvider>();
        Host.OnStepError += (_, step, exception) =>
        {
            lock (_stepErrors)
                _stepErrors.Add($"{step?.Name ?? step?.BodyType?.Name ?? "?"}: {exception}");
            Thread.Sleep(stepErrorReportDelay);
        };
    }

    public IWorkflowHost Host { get; }

    public IPersistenceProvider Persistence { get; }

    public IReadOnlyList<string> StepErrors
    {
        get
        {
            lock (_stepErrors)
                return [.. _stepErrors];
        }
    }

    public static WorkflowTestHost Start(
        Action<IWorkflowHost> registerWorkflows,
        Action<IServiceCollection>? configure = null,
        TimeSpan stepErrorReportDelay = default)
    {
        var services = new ServiceCollection()
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddSingleton<IAvatarGenerator>(new StubAvatarGenerator())
            .AddWorkflow()
            .AddWorkflowSteps();
        configure?.Invoke(services);

        var host = new WorkflowTestHost(services.BuildServiceProvider(), stepErrorReportDelay);
        registerWorkflows(host.Host);
        host.Host.Start();
        return host;
    }

    /// <summary>An event published before its WaitFor subscription is never re-matched, deadlocking the run.</summary>
    public async Task PublishWhenAwaitedAsync(string eventName, string eventKey, object eventData)
    {
        await WaitForSubscriptionsAsync(eventName, eventKey, count: 1);
        await Host.PublishEvent(eventName, eventKey, eventData);
    }

    public Task WaitForSubscriptionsAsync(string eventName, string eventKey, int count) => WaitUntilPersistedAsync(
        async () => (await Persistence.GetSubscriptions(
            eventName, eventKey, DateTime.UtcNow, TestContext.Current.CancellationToken)).Count() >= count,
        $"{count} subscriptions to the {eventName} event");

    public Task WaitForCompletionAsync(string workflowId) => WaitUntilAsync(
        async () => (await Persistence.GetWorkflowInstance(workflowId, TestContext.Current.CancellationToken)).Status
            == WorkflowStatus.Complete,
        "workflow completion");

    public Task WaitForSleepingStepAsync(string workflowId) => WaitUntilPersistedAsync(
        async () => (await Persistence.GetWorkflowInstance(workflowId, TestContext.Current.CancellationToken)).ExecutionPointers
            .Any(pointer => pointer.Status == PointerStatus.Sleeping),
        "a step of the workflow to sleep");

    public Task WaitUntilAsync(Func<bool> condition, string description)
        => WaitUntilAsync(() => Task.FromResult(condition()), description);

    public async Task WaitUntilAsync(Func<Task<bool>> condition, string description)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var deadline = DateTime.UtcNow + WaitCeiling;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await condition())
                return;

            await Task.Delay(PollInterval, cancellationToken);
        }

        var errors = StepErrors;
        throw new TimeoutException(
            $"Timed out waiting for {description}. Step errors: {(errors.Count == 0 ? "no step errors" : string.Join(Environment.NewLine, errors))}");
    }

    /// <summary>The in-memory persistence hands out the live collections the executor is changing; a read that
    /// meets one mid-change counts as "not yet".</summary>
    private Task WaitUntilPersistedAsync(Func<Task<bool>> condition, string description) => WaitUntilAsync(
        async () =>
        {
            try
            {
                return await condition();
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        },
        description);

    public void Dispose()
    {
        Host.Stop();
        _services.Dispose();
    }
}
