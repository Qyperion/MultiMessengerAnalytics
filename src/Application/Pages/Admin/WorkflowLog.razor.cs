using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

namespace MultiMessengerAnalytics.Application.Pages.Admin;

public class WorkflowLogComponent : AutoRefreshLogComponent
{
    protected const int HistoryPageSize = 15;

    [Inject]
    protected IWorkflowExecutionLog ExecutionLog { get; set; } = default!;

    protected IReadOnlyList<WorkflowExecutionRecord> Running { get; private set; } = [];
    protected IReadOnlyList<WorkflowExecutionRecord> History { get; private set; } = [];

    protected WorkflowExecutionRecord? SelectedRecord { get; set; }

    protected override void LoadData()
    {
        Running = ExecutionLog.GetRunning();
        History = ExecutionLog.GetAll()
            .Where(record => record.Status != WorkflowExecutionStatus.Running)
            .ToList();
    }

    protected override void ClearEntries() => ExecutionLog.ClearHistory();

    protected void OpenDetail(WorkflowExecutionRecord record) => SelectedRecord = record;

    protected void CloseDetail() => SelectedRecord = null;

    protected static TagColor StatusColor(WorkflowExecutionStatus status) => status switch
    {
        WorkflowExecutionStatus.Running => TagColor.Processing,
        WorkflowExecutionStatus.Completed => TagColor.Green,
        WorkflowExecutionStatus.Failed => TagColor.Red,
        WorkflowExecutionStatus.Terminated => TagColor.Orange,
        _ => TagColor.Default,
    };

    protected string FormatTimestamp(DateTime? timestampUtc)
        => timestampUtc.HasValue
            ? IsoTimestamp.ToSecond(AppState.ToDisplayTime(timestampUtc.Value))
            : Placeholder.Missing;

    protected static string FormatDuration(long? durationMs) =>
        durationMs is { } milliseconds ? TimeSpan.FromMilliseconds(milliseconds).FormatElapsed() : Placeholder.Missing;

    protected static string FormatElapsed(DateTime startedUtc)
    {
        var span = DateTime.UtcNow - startedUtc;
        if (span < TimeSpan.Zero)
            span = TimeSpan.Zero;

        return DurationFormat.FromSeconds((long)span.TotalSeconds);
    }
}
