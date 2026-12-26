using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services;

public class FloodWaitCoordinatorTests
{
    private static readonly TimeSpan CompletionBudget = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task WaitAsync_NoFloodRegistered_ReturnsImmediately()
    {
        // Arrange
        var coordinator = new FloodWaitCoordinator(new FakeTimeProvider());

        // Act
        var wait = coordinator.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        wait.IsCompletedSuccessfully.Should().BeTrue();
        await wait;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task RegisterFlood_NonPositiveSeconds_DoesNotCauseWait(int seconds)
    {
        // Arrange
        var coordinator = new FloodWaitCoordinator(new FakeTimeProvider());
        coordinator.RegisterFlood(seconds);

        // Act
        var wait = coordinator.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        wait.IsCompletedSuccessfully.Should().BeTrue();
        await wait;
    }

    [Fact]
    public async Task RegisterFlood_PositiveSeconds_BlocksUntilCancelled()
    {
        // Arrange
        var coordinator = new FloodWaitCoordinator(new FakeTimeProvider());
        coordinator.RegisterFlood(60);
        using var cts = new CancellationTokenSource();
        var wait = coordinator.WaitAsync(cts.Token);

        // Act
        await cts.CancelAsync();
        var act = async () => await wait.WaitAsync(CompletionBudget, TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task WaitAsync_AfterCooldownExpires_ReturnsWithoutWaiting()
    {
        // Arrange
        var time = new FakeTimeProvider();
        var coordinator = new FloodWaitCoordinator(time);
        coordinator.RegisterFlood(1);
        time.Advance(TimeSpan.FromSeconds(1));

        // Act
        var wait = coordinator.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        wait.IsCompletedSuccessfully.Should().BeTrue();
        await wait;
    }

    [Fact]
    public async Task WaitAsync_DuringCooldown_ReturnsOnceItElapses()
    {
        // Arrange
        var time = new FakeTimeProvider();
        var coordinator = new FloodWaitCoordinator(time);
        coordinator.RegisterFlood(12);
        var wait = coordinator.WaitAsync(TestContext.Current.CancellationToken);

        // Act
        await AdvanceUntilDone(time, wait, TimeSpan.FromSeconds(1));

        // Assert
        wait.IsCompletedSuccessfully.Should().BeTrue();
        time.GetUtcNow().Should().BeOnOrAfter(time.Start + TimeSpan.FromSeconds(12));
    }

    [Fact]
    public async Task RegisterFlood_LaterShorterFlood_DoesNotShortenActiveCooldown()
    {
        // Arrange
        var time = new FakeTimeProvider();
        var coordinator = new FloodWaitCoordinator(time);
        coordinator.RegisterFlood(60);
        coordinator.RegisterFlood(1);

        // Act
        time.Advance(TimeSpan.FromSeconds(59));
        var wait = coordinator.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        wait.IsCompleted.Should().BeFalse();
        time.Advance(TimeSpan.FromSeconds(1));
        await wait.WaitAsync(CompletionBudget, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RegisterFlood_LaterLongerFlood_ExtendsActiveCooldown()
    {
        // Arrange
        var time = new FakeTimeProvider();
        var coordinator = new FloodWaitCoordinator(time);
        coordinator.RegisterFlood(1);
        coordinator.RegisterFlood(60);

        // Act
        time.Advance(TimeSpan.FromSeconds(59));
        var wait = coordinator.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        wait.IsCompleted.Should().BeFalse();
        time.Advance(TimeSpan.FromSeconds(1));
        await wait.WaitAsync(CompletionBudget, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RegisterFlood_LongerThanAMinute_IsCappedAtAMinute()
    {
        // Arrange
        var time = new FakeTimeProvider();
        var coordinator = new FloodWaitCoordinator(time);
        coordinator.RegisterFlood(600);

        // Act
        time.Advance(TimeSpan.FromSeconds(60));
        var wait = coordinator.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        wait.IsCompletedSuccessfully.Should().BeTrue();
        await wait;
    }

    // The coordinator re-checks in slices, and a slice's continuation may run on the thread pool after the clock moved,
    // so the clock keeps moving in steps until the wait ends or the real-time budget runs out.
    private static async Task AdvanceUntilDone(FakeTimeProvider time, Task wait, TimeSpan step)
    {
        var budget = Task.Delay(CompletionBudget, TestContext.Current.CancellationToken);
        while (!wait.IsCompleted && !budget.IsCompleted)
        {
            time.Advance(step);
            await Task.WhenAny(wait, Task.Delay(TimeSpan.FromMilliseconds(10), TestContext.Current.CancellationToken));
        }
    }
}
