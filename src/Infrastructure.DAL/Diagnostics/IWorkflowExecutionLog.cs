namespace MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

/// <summary>Must be thread-safe: WorkflowCore calls it from several worker threads at once.</summary>
public interface IWorkflowExecutionLog
{
    bool IsRunning(string instanceId);

    /// <summary>Idempotent; called from step middleware because the instance id is still null in PreWorkflow.</summary>
    void EnsureStarted(string instanceId, string definitionId, int version, string? sessionId, string? parametersSummary);

    void RecordStepStarted(string instanceId, string stepName);
    void RecordStepCompleted(string instanceId, string stepName);
    void RecordStepFailed(string instanceId, string stepName, string error);

    /// <summary>A failed run keeps the error its step gave through <see cref="RecordStepFailed"/>.</summary>
    void RecordCompleted(string instanceId, string definitionId, int version, bool success);

    IReadOnlyList<WorkflowExecutionRecord> GetRunning();
    IReadOnlyList<WorkflowExecutionRecord> GetAll();

    /// <summary>Leaves the runs still going: each is recorded whole when it ends.</summary>
    void ClearHistory();
}
