using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class SupersedingRunTests
{
    [Fact]
    public async Task RunAsync_CompletesWithTheResult_WhenNothingSupersedesIt()
    {
        // Arrange
        var run = new SupersedingRun();

        // Act
        var (completed, result) = await run.RunAsync(_ => Task.FromResult(42));

        // Assert
        completed.Should().BeTrue();
        result.Should().Be(42);
    }

    [Fact]
    public async Task RunAsync_LandsNothing_WhenANewerRunStartsBeforeTheWorkFinishes()
    {
        // Arrange
        var run = new SupersedingRun();
        var firstWork = new TaskCompletionSource<string>();
        var first = run.RunAsync(_ => firstWork.Task);

        // Act
        var second = run.RunAsync(_ => Task.FromResult("second"));
        firstWork.SetResult("first");

        // Assert
        (await first).Completed.Should().BeFalse();
        (await second).Should().Be((true, "second"));
    }

    [Fact]
    public async Task RunAsync_LandsNothing_WhenTheWorkObservesTheCancellation()
    {
        // Arrange
        var run = new SupersedingRun();
        var started = run.Start();

        // Act
        run.Start();
        var (completed, _) = await started.CompleteAsync<int>(token =>
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(1);
        });

        // Assert
        completed.Should().BeFalse();
    }

    [Fact]
    public async Task Cancel_LandsNothing_ForTheRunInFlight()
    {
        // Arrange
        var run = new SupersedingRun();
        var work = new TaskCompletionSource<int>();
        var inFlight = run.RunAsync(_ => work.Task);

        // Act
        run.Cancel();
        work.SetResult(7);

        // Assert
        (await inFlight).Completed.Should().BeFalse();
    }

    [Fact]
    public void Start_CancelsThePreviousRunAtOnce_WithoutDisposingIt()
    {
        // Arrange
        var run = new SupersedingRun();
        var previous = run.Start();

        // Act
        var next = run.Start();

        // Assert
        previous.Token.IsCancellationRequested.Should().BeTrue();
        next.Token.IsCancellationRequested.Should().BeFalse();
        var observePrevious = () => previous.Token.WaitHandle;
        observePrevious.Should().NotThrow();
    }
}
