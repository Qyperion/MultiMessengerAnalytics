using AwesomeAssertions;

using LiteDB;

using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Diagnostics;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Diagnostics;

public class DiagnosticsDbStoreTests
{
    // Spent only by a failing test: a full run leaves the writer's thread waiting for its turn for seconds.
    private static readonly TimeSpan WaitCeiling = TimeSpan.FromSeconds(60);

    [Fact]
    public void EnqueueApiCall_PersistsAndQueriesRecords()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        using var store = new DiagnosticsDbStore(NewOptions(temp));

        store.EnqueueApiCall(NewRecord("Alpha"));
        store.EnqueueApiCall(NewRecord("Beta"));
        WaitForCount(store.CountApiCalls, 2);

        // Act
        var records = store.QueryApiCalls(new ApiCallLogQuery { Take = 10 });

        // Assert
        records.Should().HaveCount(2);
        records.Select(record => record.Operation).Should().BeEquivalentTo(["Alpha", "Beta"]);
    }

    [Fact]
    public void QueryApiCalls_FiltersByStatusAndOperation()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        using var store = new DiagnosticsDbStore(NewOptions(temp));

        store.EnqueueApiCall(NewRecord("Alpha", ApiCallStatus.Success));
        store.EnqueueApiCall(NewRecord("Beta", ApiCallStatus.Error));
        WaitForCount(store.CountApiCalls, 2);

        // Act
        var errors = store.QueryApiCalls(new ApiCallLogQuery { Status = ApiCallStatus.Error });
        var alphas = store.QueryApiCalls(new ApiCallLogQuery { OperationContains = "alph" });

        // Assert
        errors.Should().ContainSingle().Which.Operation.Should().Be("Beta");
        alphas.Should().ContainSingle().Which.Operation.Should().Be("Alpha");
    }

    [Fact]
    public void EnqueueApiCall_TrimsToMaxRecords()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        var options = NewOptions(temp, maxApiCallRecords: 1000);

        using (var store = new DiagnosticsDbStore(options))
        {
            for (var i = 0; i < 1500; i++)
                store.EnqueueApiCall(NewRecord($"Op{i}"));
        }

        // The store is disposed above, which drains the writer queue and applies the rolling trim.

        // Act
        using var reopened = new DiagnosticsDbStore(options);

        // Assert
        reopened.CountApiCalls().Should().BeLessThanOrEqualTo(1000);
        reopened.CountApiCalls().Should().BeGreaterThan(0);
    }

    [Fact]
    public void EnqueueApiCall_FromTwoStoresOnOneFile_PersistsEveryRecord()
    {
        // Arrange — both stores open before the first write, as two hosts over one data folder do.
        using var temp = TemporaryDirectory.Create();
        using var first = new DiagnosticsDbStore(NewOptions(temp));
        using var second = new DiagnosticsDbStore(NewOptions(temp));

        // Act
        first.EnqueueApiCall(NewRecord("First-1"));
        first.EnqueueApiCall(NewRecord("First-2"));
        second.EnqueueApiCall(NewRecord("Second-1"));
        second.EnqueueApiCall(NewRecord("Second-2"));
        WaitForCount(first.CountApiCalls, 4);

        // Assert
        first.QueryApiCalls(new ApiCallLogQuery { Take = 10 })
            .Select(record => record.Operation)
            .Should().BeEquivalentTo(["First-1", "First-2", "Second-1", "Second-2"]);
    }

    [Fact]
    public void Workflows_PersistAndReconcileRunningOnRestart()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        var options = NewOptions(temp);

        using (var store = new DiagnosticsDbStore(options))
        {
            store.UpsertWorkflow(new WorkflowExecutionRecord
            {
                InstanceId = "wf-1",
                DefinitionId = "DialogLoading",
                StartedUtc = DateTime.UtcNow,
                Status = WorkflowExecutionStatus.Running,
            });

            store.GetAllWorkflows().Should().ContainSingle().Which.InstanceId.Should().Be("wf-1");
        }

        using var reopened = new DiagnosticsDbStore(options);

        // Act
        reopened.ReconcileRunningWorkflows();

        // Assert
        reopened.GetAllWorkflows().Should().ContainSingle()
            .Which.Status.Should().Be(WorkflowExecutionStatus.Terminated);
    }

    [Fact]
    public void UpsertWorkflow_TrimsToMaxRecords()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        var firstStart = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        using (var store = new DiagnosticsDbStore(NewOptions(temp, maxWorkflowRecords: 100)))
        {
            for (var i = 0; i < 150; i++)
            {
                store.UpsertWorkflow(new WorkflowExecutionRecord
                {
                    InstanceId = $"wf-{i}",
                    StartedUtc = firstStart.AddSeconds(i),
                    Status = WorkflowExecutionStatus.Completed,
                });
            }
        }

        // Act — a store reads up to its own cap, so reopening with a higher one shows every stored run.
        using var reopened = new DiagnosticsDbStore(NewOptions(temp, maxWorkflowRecords: 1_000));
        var runs = reopened.GetAllWorkflows();

        // Assert
        runs.Should().HaveCount(100);
        runs.Min(run => run.StartedUtc).Should().Be(firstStart.AddSeconds(50));
    }

    [Fact]
    public void ClearOfSession_TakesTheRunsAndCallsOfThatSessionAlone()
    {
        // Arrange
        const string Cleared = "5f1c7a52-3b7e-4c0e-9d7e-0a4f2b61c9d1";
        const string Other = "a83d0c11-64a4-4f0a-8a55-7be0d92f4e27";
        using var temp = TemporaryDirectory.Create();
        using var store = new DiagnosticsDbStore(NewOptions(temp));
        store.UpsertWorkflow(NewRun("mine", Cleared, "dialog=Pat (7)"));
        store.UpsertWorkflow(NewRun("theirs", Other, "dialog=Robin (8)"));
        store.UpsertWorkflow(NewRun("mine, before runs had a session", sessionId: null, $"session={DiagnosticsMasking.Session(Cleared)}, dialog=Pat (7)"));
        store.UpsertWorkflow(NewRun("theirs, before runs had a session", sessionId: null, $"session={DiagnosticsMasking.Session(Other)}, dialog=Robin (8)"));
        store.UpsertWorkflow(NewRun("of no session", sessionId: null, parameters: null));
        store.EnqueueApiCall(NewRecord("Mine", sessionId: Cleared));
        store.EnqueueApiCall(NewRecord("Theirs", sessionId: Other));
        WaitForCount(store.CountApiCalls, 2);

        // Act
        store.ClearOfSession(Cleared);

        // Assert
        store.GetAllWorkflows().Select(run => run.InstanceId)
            .Should().BeEquivalentTo(["theirs", "theirs, before runs had a session", "of no session"]);
        store.QueryApiCalls(new ApiCallLogQuery { Take = 10 }).Should().ContainSingle().Which.Operation.Should().Be("Theirs");
    }

    [Fact]
    public void ACallOfAClearedSession_ThatEndsLater_IsNotWritten()
    {
        // Arrange
        const string Cleared = "5f1c7a52-3b7e-4c0e-9d7e-0a4f2b61c9d1";
        using var temp = TemporaryDirectory.Create();
        var store = new DiagnosticsDbStore(NewOptions(temp));
        store.ClearOfSession(Cleared);

        // Act
        store.EnqueueApiCall(NewRecord("Late", sessionId: Cleared));
        store.EnqueueApiCall(NewRecord("Of no session"));
        store.Dispose();

        // Assert
        using var reopened = new DiagnosticsDbStore(NewOptions(temp));
        reopened.QueryApiCalls(new ApiCallLogQuery { Take = 10 }).Should().ContainSingle().Which.Operation.Should().Be("Of no session");
    }

    [Fact]
    public void Dispose_PersistsEveryQueuedRecord()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        var store = new DiagnosticsDbStore(NewOptions(temp));
        for (var i = 0; i < 1200; i++)
            store.EnqueueApiCall(NewRecord($"Op{i}"));

        // Act
        store.Dispose();

        // Assert
        using var reopened = new DiagnosticsDbStore(NewOptions(temp));
        reopened.CountApiCalls().Should().Be(1200);
    }

    [Fact]
    public async Task Dispose_WhenTheWriterLeavesItsBatchWithinTheGrace_WaitsForIt()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var temp = TemporaryDirectory.Create();
        using var batch = new HeldBatch();
        var store = new DiagnosticsDbStore(
            NewOptions(temp, writerDrainTimeout: TimeSpan.FromMilliseconds(50), writerCancelGrace: WaitCeiling),
            batch.Mapper);
        store.EnqueueApiCall(NewRecord("Held"));
        await batch.Writing.WaitAsync(WaitCeiling, cancellationToken);

        // Act
        var disposing = Task.Run(store.Dispose, cancellationToken);
        var firstDone = await Task.WhenAny(disposing, Task.Delay(TimeSpan.FromMilliseconds(300), cancellationToken));
        batch.Release();

        // Assert
        firstDone.Should().NotBeSameAs(disposing);
        await disposing.WaitAsync(WaitCeiling, cancellationToken);
        using var reopened = new DiagnosticsDbStore(NewOptions(temp));
        reopened.CountApiCalls().Should().Be(1);
    }

    [Fact]
    public async Task Dispose_WhenTheWriterOutlastsBothBudgets_ReturnsAndLeavesTheDatabaseToTheWriter()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var temp = TemporaryDirectory.Create();
        using var batch = new HeldBatch();
        var store = new DiagnosticsDbStore(
            NewOptions(temp, writerDrainTimeout: TimeSpan.FromMilliseconds(50), writerCancelGrace: TimeSpan.FromMilliseconds(50)),
            batch.Mapper);
        store.EnqueueApiCall(NewRecord("Held"));
        await batch.Writing.WaitAsync(WaitCeiling, cancellationToken);

        // Act
        var disposing = Task.Run(store.Dispose, cancellationToken);
        var firstDone = await Task.WhenAny(disposing, Task.Delay(WaitCeiling, cancellationToken));
        batch.Release();

        // Assert
        firstDone.Should().BeSameAs(disposing);
        disposing.IsCompletedSuccessfully.Should().BeTrue();
        using var reopened = new DiagnosticsDbStore(NewOptions(temp));
        WaitForCount(reopened.CountApiCalls, 1);
    }

    [Theory]
    [InlineData("zeros")]
    [InlineData("noise")]
    [InlineData("half")]
    public void ADamagedFile_IsReplacedByANewOne(string left)
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        using (var before = new DiagnosticsDbStore(NewOptions(temp)))
        {
            for (var i = 0; i < 1000; i++)
                before.EnqueueApiCall(NewRecord($"Op{i}"));
        }

        var path = temp.GetFilePath("diagnostics.db");
        var file = File.ReadAllBytes(path);
        var noise = new byte[file.Length];
        new Random(1).NextBytes(noise);
        File.WriteAllBytes(path, left switch
        {
            "zeros" => new byte[file.Length],
            // LiteDB fails on it with an exception not its own.
            "noise" => noise,
            _ => file[..(file.Length / 2)],
        });

        // Act
        using var store = new DiagnosticsDbStore(NewOptions(temp));
        store.UpsertWorkflow(NewRun("after", sessionId: null, parameters: null));
        store.EnqueueApiCall(NewRecord("After"));

        // Assert
        WaitForCount(store.CountApiCalls, 1);
        store.QueryApiCalls(new ApiCallLogQuery()).Should().ContainSingle().Which.Operation.Should().Be("After");
        store.GetAllWorkflows().Should().ContainSingle().Which.InstanceId.Should().Be("after");
    }

    /// <param name="writerDrainTimeout">Without it a store writes its whole queue on dispose, however slow the machine is.</param>
    private static DiagnosticsOptions NewOptions(
        TemporaryDirectory temp,
        int maxApiCallRecords = DiagnosticsOptions.DefaultMaxApiCallRecords,
        int maxWorkflowRecords = DiagnosticsOptions.DefaultMaxWorkflowRecords,
        TimeSpan? writerDrainTimeout = null,
        TimeSpan? writerCancelGrace = null)
    {
        var defaults = new DiagnosticsOptions { DatabasePath = temp.GetFilePath("diagnostics.db") };
        return new()
        {
            DatabasePath = defaults.DatabasePath,
            MaxApiCallRecords = maxApiCallRecords,
            MaxWorkflowRecords = maxWorkflowRecords,
            WriterDrainTimeout = writerDrainTimeout ?? WaitCeiling,
            WriterCancelGrace = writerCancelGrace ?? defaults.WriterCancelGrace,
        };
    }

    // LiteDB maps a batch lazily inside its insert, so a serializer that blocks holds the writer within an open
    // database operation.
    private sealed class HeldBatch : IDisposable
    {
        private readonly TaskCompletionSource _writing = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ManualResetEventSlim _released = new();

        public HeldBatch()
        {
            var plain = new BsonMapper();
            Mapper = new BsonMapper();
            Mapper.RegisterType<ApiCallRecord>(
                record =>
                {
                    _writing.TrySetResult();
                    _released.Wait();
                    return plain.ToDocument(record);
                },
                document => plain.ToObject<ApiCallRecord>(document.AsDocument));
        }

        public BsonMapper Mapper { get; }

        public Task Writing => _writing.Task;

        public void Release() => _released.Set();

        // Left undisposed: the writer may still be leaving the wait when the test ends.
        public void Dispose() => _released.Set();
    }

    private static WorkflowExecutionRecord NewRun(string instanceId, string? sessionId, string? parameters) => new()
    {
        InstanceId = instanceId,
        DefinitionId = "DialogLoading",
        StartedUtc = DateTime.UtcNow,
        Status = WorkflowExecutionStatus.Completed,
        SessionId = DiagnosticsMasking.Session(sessionId),
        ParametersSummary = parameters,
    };

    private static ApiCallRecord NewRecord(string operation, ApiCallStatus status = ApiCallStatus.Success, string? sessionId = null)
        => new()
        {
            SessionId = DiagnosticsMasking.Session(sessionId),
            TimestampUtc = DateTime.UtcNow,
            Provider = "Telegram",
            Operation = operation,
            Status = status,
            DurationMs = 1,
        };

    private static void WaitForCount(Func<int> count, int expected)
    {
        var stopwatch = Stopwatch.StartNew();
        while (count() < expected && stopwatch.Elapsed < WaitCeiling)
            Thread.Sleep(20);

        count().Should().BeGreaterThanOrEqualTo(expected);
    }
}
