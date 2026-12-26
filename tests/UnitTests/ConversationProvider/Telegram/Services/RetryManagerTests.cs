using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

using System.Net.Sockets;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services;

public class RetryManagerTests
{
    [Fact]
    public async Task ExecuteWithRetries_HonoursCancellationDuringDelay()
    {
        // Arrange
        var manager = new RetryManager(TimeSpan.FromSeconds(5), retryCount: 10, shouldRetry: _ => true);
        using var cts = new CancellationTokenSource();
        var attempts = 0;

        async Task<int> AlwaysThrowing()
        {
            await Task.Yield();
            attempts++;
            await cts.CancelAsync();
            throw new InvalidOperationException("simulate transient failure");
        }

        // Act
        var task = manager.ExecuteWithRetries(AlwaysThrowing, cts.Token);

        // Assert
        var act = async () => await task;
        await act.Should().ThrowAsync<OperationCanceledException>();

        attempts.Should().Be(1, "cancellation must interrupt the retry delay instead of starting another attempt");
    }

    [Fact]
    public async Task ExecuteWithRetries_DoesNotConsumeCancellationsBeforeStart()
    {
        // Arrange
        var manager = new RetryManager(TimeSpan.Zero, retryCount: 0, shouldRetry: _ => true);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act
        var act = async () => await manager.ExecuteWithRetries(() => Task.FromResult(42), cts.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ExecuteWithRetries_SucceedsAfterTransientFailures()
    {
        // Arrange
        var manager = new RetryManager(TimeSpan.FromMilliseconds(1), retryCount: 3, shouldRetry: _ => true);
        int attempts = 0;

        // Act
        var result = await manager.ExecuteWithRetries(async () =>
        {
            await Task.Yield();
            attempts++;
            if (attempts < 3)
                throw new InvalidOperationException("transient");
            return "ok";
        }, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("ok");
        attempts.Should().Be(3);
    }

    [Fact]
    public async Task ExecuteWithRetries_RetriesTransientConnectivityFault_ThenSucceeds()
    {
        // Arrange
        var manager = new RetryManager(
            TimeSpan.FromMilliseconds(1),
            retryCount: 3,
            shouldRetry: ConnectivityFault.IsTransient);
        var attempts = 0;

        // Act
        var result = await manager.ExecuteWithRetries(async () =>
        {
            await Task.Yield();
            attempts++;
            if (attempts < 3)
                throw new SocketException((int)SocketError.TimedOut);
            return "ok";
        }, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("ok");
        attempts.Should().Be(3);
    }

    [Fact]
    public async Task ExecuteWithRetries_DoesNotRetryTerminalAuthError()
    {
        // Arrange
        var manager = new RetryManager(
            TimeSpan.FromMilliseconds(1),
            retryCount: 3,
            shouldRetry: ConnectivityFault.IsTransient);
        var attempts = 0;

        // Act
        var act = async () => await manager.ExecuteWithRetries<string>(async () =>
        {
            await Task.Yield();
            attempts++;
            throw new InvalidVerificationCodeException();
        }, TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<InvalidVerificationCodeException>();
        attempts.Should().Be(1, "a terminal auth error is not a transient connectivity fault");
    }
}
