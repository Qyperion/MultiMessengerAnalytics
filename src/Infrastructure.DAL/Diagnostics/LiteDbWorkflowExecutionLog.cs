using MultiMessengerAnalytics.ConversationProvider.Diagnostics;

using System.Collections.Concurrent;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

/// <summary>Persists a run only on start and completion; per-step updates stay in memory to keep writes low.</summary>
public sealed class LiteDbWorkflowExecutionLog : IWorkflowExecutionLog
{
    private readonly DiagnosticsDbStore _store;
    private readonly TimeProvider _clock;
    private readonly ConcurrentDictionary<string, WorkflowExecutionRecord> _running = new();

    public LiteDbWorkflowExecutionLog(DiagnosticsDbStore store, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        _store = store;
        _clock = clock ?? TimeProvider.System;
        _store.ReconcileRunningWorkflows();
    }

    private DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

    public bool IsRunning(string instanceId)
        => !string.IsNullOrEmpty(instanceId) && _running.ContainsKey(instanceId);

    public void EnsureStarted(string instanceId, string definitionId, int version, string? sessionId, string? parametersSummary)
    {
        if (string.IsNullOrEmpty(instanceId))
            return;

        var record = new WorkflowExecutionRecord
        {
            InstanceId = instanceId,
            DefinitionId = definitionId,
            Version = version,
            StartedUtc = UtcNow,
            Status = WorkflowExecutionStatus.Running,
            SessionId = DiagnosticsMasking.Session(sessionId),
            ParametersSummary = parametersSummary,
        };

        if (_running.TryAdd(instanceId, record))
            _store.UpsertWorkflow(record);
    }

    public void RecordStepStarted(string instanceId, string stepName)
    {
        if (_running.TryGetValue(instanceId, out var record))
            record.CurrentStep = stepName;
    }

    public void RecordStepCompleted(string instanceId, string stepName)
    {
        // A single workflow instance runs its steps sequentially, so a plain increment is safe here.
        if (_running.TryGetValue(instanceId, out var record))
            record.StepsCompleted++;
    }

    public void RecordStepFailed(string instanceId, string stepName, string error)
    {
        if (!_running.TryGetValue(instanceId, out var record))
            return;

        record.StepsFailed++;
        record.Error = error;
    }

    public void RecordCompleted(string instanceId, string definitionId, int version, bool success)
    {
        if (string.IsNullOrEmpty(instanceId))
            return;

        if (!_running.TryRemove(instanceId, out var record))
            record = new WorkflowExecutionRecord
            {
                InstanceId = instanceId,
                StartedUtc = UtcNow,
            };

        // A run never tracked (no steps) still gets its labels from PostWorkflow.
        record.DefinitionId ??= definitionId;
        if (record.Version == 0)
            record.Version = version;

        record.CompletedUtc = UtcNow;
        record.DurationMs = (long)(record.CompletedUtc.Value - record.StartedUtc).TotalMilliseconds;
        record.Status = success ? WorkflowExecutionStatus.Completed : WorkflowExecutionStatus.Failed;

        _store.UpsertWorkflow(record);
    }

    public IReadOnlyList<WorkflowExecutionRecord> GetRunning()
        => _running.Values.OrderBy(record => record.StartedUtc).ToList();

    public IReadOnlyList<WorkflowExecutionRecord> GetAll() => _store.GetAllWorkflows();

    public void ClearHistory() => _store.ClearFinishedWorkflows();
}
