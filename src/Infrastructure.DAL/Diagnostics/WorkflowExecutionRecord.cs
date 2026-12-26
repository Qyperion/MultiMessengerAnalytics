using LiteDB;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

public sealed class WorkflowExecutionRecord
{
    [BsonId]
    public string InstanceId { get; set; } = string.Empty;
    public string? DefinitionId { get; set; }
    public int Version { get; set; }
    public DateTime StartedUtc { get; set; }
    public DateTime? CompletedUtc { get; set; }
    public WorkflowExecutionStatus Status { get; set; }
    public string? CurrentStep { get; set; }
    public int StepsCompleted { get; set; }
    public int StepsFailed { get; set; }
    public string? ParametersSummary { get; set; }

    /// <summary>Masked, as on an <see cref="ConversationProvider.Diagnostics.ApiCallRecord"/>.</summary>
    public string? SessionId { get; set; }
    public string? Error { get; set; }
    public long? DurationMs { get; set; }
}
