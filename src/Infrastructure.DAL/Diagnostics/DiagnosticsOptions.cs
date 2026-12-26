namespace MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

public sealed class DiagnosticsOptions
{
    public const int DefaultMaxApiCallRecords = 50_000;
    public const int DefaultMaxWorkflowRecords = 5_000;

    // A configured cap below these is raised to them.
    public const int MinApiCallRecords = 1_000;
    public const int MinWorkflowRecords = 100;

    public required string DatabasePath { get; init; }
    public int MaxApiCallRecords { get; init; } = DefaultMaxApiCallRecords;
    public int MaxWorkflowRecords { get; init; } = DefaultMaxWorkflowRecords;

    internal TimeSpan WriterDrainTimeout { get; init; } = TimeSpan.FromSeconds(5);
    internal TimeSpan WriterCancelGrace { get; init; } = TimeSpan.FromSeconds(2);
}
