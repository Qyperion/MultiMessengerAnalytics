using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Diagnostics;

public class LiteDbWorkflowExecutionLogTests
{
    private const string Session = "5f1c7a52-3b7e-4c0e-9d7e-0a4f2b61c9d1";

    [Fact]
    public void EnsureStarted_IsIdempotent_AndTracksRunning()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        using var store = new DiagnosticsDbStore(NewOptions(temp));
        var log = new LiteDbWorkflowExecutionLog(store);

        log.EnsureStarted("wf-1", "DialogLoading", 1, Session, "dialog=Pat");

        // Act
        log.EnsureStarted("wf-1", "DialogLoading", 1, Session, "dialog=Pat");

        // Assert
        log.IsRunning("wf-1").Should().BeTrue();
        log.GetRunning().Should().ContainSingle().Which.DefinitionId.Should().Be("DialogLoading");
    }

    [Fact]
    public void RecordCompleted_MovesRunToHistoryWithDefinitionAndSteps()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        using var store = new DiagnosticsDbStore(NewOptions(temp));
        var log = new LiteDbWorkflowExecutionLog(store);

        log.EnsureStarted("wf-1", "DialogLoading", 1, Session, "dialog=Pat");
        log.RecordStepCompleted("wf-1", "Step1");

        // Act
        log.RecordCompleted("wf-1", "DialogLoading", 1, success: true);

        // Assert
        log.IsRunning("wf-1").Should().BeFalse();
        log.GetRunning().Should().BeEmpty();

        var history = log.GetAll();
        history.Should().ContainSingle();
        history[0].DefinitionId.Should().Be("DialogLoading");
        history[0].Status.Should().Be(WorkflowExecutionStatus.Completed);
        history[0].StepsCompleted.Should().Be(1);
    }

    [Fact]
    public void RecordCompleted_WithoutStart_StillLabelsRun()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        using var store = new DiagnosticsDbStore(NewOptions(temp));
        var log = new LiteDbWorkflowExecutionLog(store);

        log.RecordCompleted("wf-2", "MainDashboard", 2, success: true);

        // Act
        var history = log.GetAll();

        // Assert
        history.Should().ContainSingle();
        history[0].DefinitionId.Should().Be("MainDashboard");
        history[0].Status.Should().Be(WorkflowExecutionStatus.Completed);
    }

    [Fact]
    public void ClearHistory_LeavesARunningOne_WhichEndsWithItsWholeRecord()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        using var store = new DiagnosticsDbStore(NewOptions(temp));
        var log = new LiteDbWorkflowExecutionLog(store);
        log.EnsureStarted("finished", "DialogLoading", 1, Session, "dialog=Pat");
        log.RecordCompleted("finished", "DialogLoading", 1, success: true);
        log.EnsureStarted("running", "GlobalLoading", 1, Session, "chats=3");
        log.RecordStepCompleted("running", "Step1");

        // Act
        log.ClearHistory();

        // Assert
        log.GetAll().Select(run => run.InstanceId).Should().Equal("running");
        var running = log.GetRunning().Should().ContainSingle().Subject;

        log.RecordCompleted("running", "GlobalLoading", 1, success: true);
        var ended = log.GetAll().Should().ContainSingle().Subject;
        ended.StartedUtc.Should().BeCloseTo(running.StartedUtc, TimeSpan.FromMilliseconds(1));
        (ended.Status, ended.StepsCompleted, ended.ParametersSummary).Should().Be((WorkflowExecutionStatus.Completed, 1, "chats=3"));
    }

    [Fact]
    public void ARunOfAClearedSession_LeavesNoRecord_HoweverLateItEnds()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        using var store = new DiagnosticsDbStore(NewOptions(temp));
        var log = new LiteDbWorkflowExecutionLog(store);
        log.EnsureStarted("running", "DialogLoading", 1, Session, "dialog=Pat");

        // Act
        store.ClearOfSession(Session);
        var whileRunning = log.GetAll();
        log.RecordCompleted("running", "DialogLoading", 1, success: false);

        // Assert
        whileRunning.Should().BeEmpty();
        log.GetAll().Should().BeEmpty();
        log.GetRunning().Should().BeEmpty();
    }

    private static DiagnosticsOptions NewOptions(TemporaryDirectory temp)
        => new() { DatabasePath = temp.GetFilePath("diagnostics.db") };
}
