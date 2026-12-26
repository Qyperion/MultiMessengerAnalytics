using LiteDB;

using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

using System.Threading.Channels;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

public sealed class DiagnosticsDbStore : ISessionDiagnostics, IDisposable
{
    private const string ApiCallsCollectionName = "api_calls";
    private const string WorkflowRunsCollectionName = "workflow_runs";
    private const int MaxBatchSize = 500;

    private readonly TimeSpan _writerDrainTimeout;
    private readonly TimeSpan _writerCancelGrace;
    private readonly LiteDatabase _db;
    private readonly ILiteCollection<ApiCallRecord> _apiCalls;
    private readonly ILiteCollection<WorkflowExecutionRecord> _workflowRuns;
    private readonly int _maxApiCallRecords;
    private readonly int _maxWorkflowRecords;

    private readonly Channel<ApiCallRecord> _apiCallChannel;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _writerTask;
    private volatile bool _disposed;

    // Masked, and held together with every write: a write that has passed the check is done before the rows go.
    private readonly HashSet<string> _clearedSessions = [];
    private readonly Lock _writing = new();

    // Not BsonMapper.Global: parallel stores (unit tests) race on its first-time mapping and intermittently throw
    // "Member <name> not found on BsonMapper".
    public DiagnosticsDbStore(DiagnosticsOptions options)
        : this(options, new BsonMapper())
    {
    }

    internal DiagnosticsDbStore(DiagnosticsOptions options, BsonMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(options);

        _maxApiCallRecords = Math.Max(DiagnosticsOptions.MinApiCallRecords, options.MaxApiCallRecords);
        _maxWorkflowRecords = Math.Max(DiagnosticsOptions.MinWorkflowRecords, options.MaxWorkflowRecords);
        _writerDrainTimeout = options.WriterDrainTimeout;
        _writerCancelGrace = options.WriterCancelGrace;

        _db = OpenOrStartAnew(options.DatabasePath, mapper);
        _apiCalls = _db.GetCollection<ApiCallRecord>(ApiCallsCollectionName);
        _workflowRuns = _db.GetCollection<WorkflowExecutionRecord>(WorkflowRunsCollectionName);

        _apiCallChannel = Channel.CreateUnbounded<ApiCallRecord>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });
        _writerTask = Task.Run(() => ProcessApiCallQueueAsync(_cts.Token));
    }

    /// <summary>A power cut or a failing disk leaves the file unreadable, and a log is not worth the start of the app: a
    /// damaged one is deleted, as nobody could read it and the names of chats in it would outlive their account's data.</summary>
    private static LiteDatabase OpenOrStartAnew(string path, BsonMapper mapper)
    {
        try
        {
            return Open(path, mapper);
        }
        catch (Exception damage) when (damage is not (IOException or UnauthorizedAccessException))
        {
            Log.Warning(damage, "The diagnostics log {Path} is damaged and starts anew", path);
            File.Delete(path);
            // LiteDB's own journal beside it.
            File.Delete(Path.ChangeExtension(path, null) + "-log" + Path.GetExtension(path));
            return Open(path, mapper);
        }
    }

    private static LiteDatabase Open(string path, BsonMapper mapper)
    {
        var database = LiteDatabaseProvider.OpenSharedDatabase(path, mapper);
        try
        {
            // A shared database reads its file only with an operation, and a count walks a whole collection: half a file opens.
            database.Pragma("UTC_DATE", true);
            database.GetCollection(ApiCallsCollectionName).Count();
            database.GetCollection(WorkflowRunsCollectionName).Count();
            database.GetCollection<WorkflowExecutionRecord>(WorkflowRunsCollectionName).EnsureIndex(x => x.StartedUtc);
            return database;
        }
        catch
        {
            database.Dispose();
            throw;
        }
    }

    public void EnqueueApiCall(ApiCallRecord record)
    {
        if (_disposed || record is null)
            return;

        // The id stays 0: LiteDB assigns it under the shared file lock, so two hosts never hand out the same id.
        _apiCallChannel.Writer.TryWrite(record);
    }

    public int CountApiCalls()
    {
        if (_disposed)
            return 0;

        try
        {
            return _apiCalls.Count();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to count diagnostics API-call records");
            return 0;
        }
    }

    public IReadOnlyList<ApiCallRecord> QueryApiCalls(ApiCallLogQuery filter)
    {
        if (_disposed)
            return [];

        filter ??= new ApiCallLogQuery();
        try
        {
            var ordered = _apiCalls.Query().OrderByDescending(x => x.Id).ToEnumerable();
            return Filter(ordered, filter)
                .Take(Math.Max(0, filter.Take))
                .ToList();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to query diagnostics API-call records");
            return [];
        }
    }

    public void ClearApiCalls()
    {
        if (_disposed)
            return;

        try
        {
            _apiCalls.DeleteAll();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to clear diagnostics API-call records");
        }
    }

    private static IEnumerable<ApiCallRecord> Filter(IEnumerable<ApiCallRecord> records, ApiCallLogQuery filter)
    {
        foreach (var record in records)
        {
            if (filter.Status.HasValue && record.Status != filter.Status.Value)
                continue;

            if (!string.IsNullOrWhiteSpace(filter.OperationContains)
                && (record.Operation is null || !record.Operation.Contains(filter.OperationContains, StringComparison.OrdinalIgnoreCase)))
                continue;

            yield return record;
        }
    }

    private async Task ProcessApiCallQueueAsync(CancellationToken token)
    {
        var reader = _apiCallChannel.Reader;
        var batch = new List<ApiCallRecord>(MaxBatchSize);
        try
        {
            while (await reader.WaitToReadAsync(token).ConfigureAwait(false))
            {
                batch.Clear();
                while (batch.Count < MaxBatchSize && reader.TryRead(out var record))
                    batch.Add(record);

                if (batch.Count > 0)
                    WriteApiCallBatch(batch);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Diagnostics API-call writer stopped unexpectedly");
        }
    }

    private void WriteApiCallBatch(List<ApiCallRecord> batch)
    {
        try
        {
            lock (_writing)
            {
                batch.RemoveAll(record => IsCleared(record.SessionId));
                if (batch.Count == 0)
                    return;

                _apiCalls.Insert(batch);
            }

            TrimApiCalls(batch[^1].Id);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to persist {Count} diagnostics API-call records", batch.Count);
        }
    }

    private void TrimApiCalls(long newestId)
    {
        if (_apiCalls.Count() <= _maxApiCallRecords)
            return;

        // Ids are monotonic, so everything below this threshold is older than the newest cap records.
        var threshold = newestId - _maxApiCallRecords;
        if (threshold > 0)
            _apiCalls.DeleteMany(x => x.Id <= threshold);
    }

    public void UpsertWorkflow(WorkflowExecutionRecord record)
    {
        if (_disposed || record is null || string.IsNullOrEmpty(record.InstanceId))
            return;

        try
        {
            lock (_writing)
            {
                if (IsCleared(record.SessionId))
                    return;

                _workflowRuns.Upsert(record);
            }

            TrimWorkflowRuns();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to persist workflow execution record {InstanceId}", record.InstanceId);
        }
    }

    public IReadOnlyList<WorkflowExecutionRecord> GetAllWorkflows()
    {
        if (_disposed)
            return [];

        try
        {
            return _workflowRuns.Query()
                .OrderByDescending(x => x.StartedUtc)
                .Limit(_maxWorkflowRecords)
                .ToList();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to query workflow execution records");
            return [];
        }
    }

    public void ClearFinishedWorkflows()
    {
        if (_disposed)
            return;

        try
        {
            _workflowRuns.DeleteMany(x => x.Status != WorkflowExecutionStatus.Running);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to clear workflow execution records");
        }
    }

    public void ClearOfSession(string sessionId)
    {
        if (_disposed || DiagnosticsMasking.Session(sessionId) is not { } session)
            return;

        // A run recorded before it had its session apart names it only among its parameters.
        var amongParameters = $"session={session}";
        try
        {
            lock (_writing)
            {
                _clearedSessions.Add(session);
                _workflowRuns.DeleteMany(run => run.SessionId == session
                    || (run.SessionId == null && run.ParametersSummary != null && run.ParametersSummary.StartsWith(amongParameters)));
                _apiCalls.DeleteMany(call => call.SessionId == session);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to clear the diagnostics records of session {SessionId}", session);
        }
    }

    private bool IsCleared(string? session) => session is not null && _clearedSessions.Contains(session);

    public void ReconcileRunningWorkflows()
    {
        if (_disposed)
            return;

        try
        {
            var stale = _workflowRuns.FindAll()
                .Where(record => record.Status == WorkflowExecutionStatus.Running)
                .ToList();

            foreach (var record in stale)
            {
                record.Status = WorkflowExecutionStatus.Terminated;
                record.Error ??= "Interrupted by application restart";
                _workflowRuns.Update(record);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to reconcile running workflow records on startup");
        }
    }

    private void TrimWorkflowRuns()
    {
        if (_workflowRuns.Count() <= _maxWorkflowRecords)
            return;

        var cutoff = _workflowRuns.Query()
            .OrderByDescending(x => x.StartedUtc)
            .Skip(_maxWorkflowRecords)
            .FirstOrDefault()?.StartedUtc;

        if (cutoff is { } cutoffValue)
            _workflowRuns.DeleteMany(x => x.StartedUtc <= cutoffValue);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        _apiCallChannel.Writer.TryComplete();
        if (!_writerTask.Wait(_writerDrainTimeout))
        {
            _cts.Cancel();
            if (!_writerTask.Wait(_writerCancelGrace))
            {
                // A database disposed under a running LiteDB operation tears the engine down mid-write and releases
                // a mutex this thread does not own, so the writer closes it once it leaves.
                Log.Warning(
                    "Diagnostics writer is still writing {Waited} after shutdown began; the database closes when it finishes",
                    _writerDrainTimeout + _writerCancelGrace);
                _ = _writerTask.ContinueWith(
                    _ => ReleaseStorage(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
                return;
            }
        }

        ReleaseStorage();
    }

    private void ReleaseStorage()
    {
        try
        {
            _cts.Dispose();
            _db.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to close the diagnostics database");
        }
    }
}
