using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;

using Serilog;

using System.Runtime.ExceptionServices;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public static class WorkflowRetryHelper
{
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(60);

    // Retrying into a longer wait only deepens the penalty. A constant rather than a provider's own setting, since
    // this layer is provider-agnostic.
    private static readonly TimeSpan ThrottleFailFastThreshold = TimeSpan.FromMinutes(5);

    private const int DefaultMaxAttempts = 10;

    internal static Func<TimeSpan, CancellationToken, Task> DelayAsync { get; set; } = Task.Delay;

    private static readonly object Done = new();

    private static readonly AsyncLocal<IShowsProviderWaits?> WaitsShownBy = new();

    /// <summary>Until disposed, each pause a messenger asks for in this flow is told to <paramref name="shower"/> while it
    /// lasts.</summary>
    public static IDisposable ShowWaitsTo(IShowsProviderWaits? shower)
    {
        var outer = WaitsShownBy.Value;
        WaitsShownBy.Value = shower;
        return new WaitShowing(outer);
    }

    private sealed class WaitShowing(IShowsProviderWaits? outer) : IDisposable
    {
        public void Dispose() => WaitsShownBy.Value = outer;
    }

    /// <summary>A call the step cannot go on without: passing failures are retried, and what still fails fails the step,
    /// which ends the load with the reason its page shows (<see cref="LoadFailureReason"/>).</summary>
    public static async Task<T> RequiredAsync<T>(
        Func<CancellationToken, Task<T>> call,
        string operationName,
        CancellationToken cancellationToken,
        int maxAttempts = DefaultMaxAttempts)
    {
        try
        {
            return await RetryAsync(call, operationName, cancellationToken, maxAttempts).ConfigureAwait(false);
        }
        catch (Exception lastFailure) when (IsTransient(lastFailure))
        {
            Log.Error(lastFailure, "{Operation} failed after {Attempts} attempts", operationName, maxAttempts);
            if (RetriesExhaustedException.After(lastFailure) is { } worded)
                throw worded;

            throw;
        }
    }

    /// <summary>A call the step goes on without: passing failures are retried, and what still fails is a warning in the
    /// log and no answer. A call that may answer null itself goes through the overload that tells whether it went
    /// through.</summary>
    /// <param name="withoutIt">What the step does instead, for the log.</param>
    /// <param name="round">Given by a step that makes many such calls, so a failure that lasts ends them all.</param>
    public static async Task<T?> OptionalAsync<T>(
        Func<CancellationToken, Task<T>> call,
        string operationName,
        string withoutIt,
        CancellationToken cancellationToken,
        int maxAttempts = DefaultMaxAttempts,
        OptionalCallRound? round = null)
        where T : class
    {
        if (round?.HasEnded is true)
            return null;

        try
        {
            return await RetryAsync(call, operationName, cancellationToken, maxAttempts).ConfigureAwait(false);
        }
        catch (LoadStoppedException stop)
        {
            round?.Note(stop);
            return null;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            round?.Note(ex);
            Log.Warning(ex, "{Operation} failed; {WithoutIt}", operationName, withoutIt);
            return null;
        }
    }

    /// <returns>Whether the call went through.</returns>
    public static async Task<bool> OptionalAsync(
        Func<CancellationToken, Task> call,
        string operationName,
        string withoutIt,
        CancellationToken cancellationToken,
        int maxAttempts = DefaultMaxAttempts,
        OptionalCallRound? round = null)
        => await OptionalAsync(Completing(call), operationName, withoutIt, cancellationToken, maxAttempts, round).ConfigureAwait(false) is not null;

    private static Func<CancellationToken, Task<object>> Completing(Func<CancellationToken, Task> call) => async token =>
    {
        await call(token).ConfigureAwait(false);
        return Done;
    };

    /// <summary>A stop of the load by its user ends what the call waits for: the pause before the next try, or one the
    /// messenger's client sits out itself.</summary>
    private static async Task<T> RetryAsync<T>(
        Func<CancellationToken, Task<T>> call,
        string operationName,
        CancellationToken cancellationToken,
        int maxAttempts)
    {
        var stopToken = WaitsShownBy.Value?.StopToken ?? CancellationToken.None;
        using var untilStopped = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stopToken);
        try
        {
            return await AttemptAsync(call, operationName, untilStopped.Token, maxAttempts).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stopToken.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new LoadStoppedException();
        }
    }

    /// <summary>Throws the last failure as it came once the tries run out, for the caller's policy to word or log.</summary>
    private static async Task<T> AttemptAsync<T>(
        Func<CancellationToken, Task<T>> call,
        string operationName,
        CancellationToken cancellationToken,
        int maxAttempts)
    {
        var attempt = 0;
        Exception? lastException = null;
        while (attempt < maxAttempts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return await call(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (IsTransient(ex))
            {
                attempt++;
                lastException = ex;

                var throttled = ex as ProviderThrottledException;
                var requestedWait = throttled?.RetryAfter is { } stated && stated > TimeSpan.Zero ? stated : (TimeSpan?)null;
                if (throttled is not null && requestedWait is { } requested && requested > ThrottleFailFastThreshold)
                {
                    // No stack: a long wait is expected back-pressure, not a code fault.
                    Log.Warning("{Operation}: {Messenger} asked to wait {Requested}s, above the {Threshold}s ceiling; failing the step instead of retrying",
                        operationName, throttled.MessengerName, (int)requested.TotalSeconds, (int)ThrottleFailFastThreshold.TotalSeconds);
                    throw new ThrottleWaitTooLongException(throttled.MessengerName, requested);
                }

                if (attempt >= maxAttempts)
                    break;

                var delay = ResolveDelay(requestedWait, attempt);
                if (throttled is not null && requestedWait is { } wait)
                {
                    // Expected throttling, so below Warning and without a stack.
                    Log.Information("{Operation}: {Messenger} asked to wait {Requested}s; retrying in {Delay}s (attempt {Attempt}/{Max})",
                        operationName, throttled.MessengerName, wait.TotalSeconds, delay.TotalSeconds, attempt, maxAttempts);
                }
                else
                {
                    Log.Warning("{Operation}: transient failure ({Error}); retrying in {Delay}s (attempt {Attempt}/{Max})",
                        operationName, ex.Message, delay.TotalSeconds, attempt, maxAttempts);
                }

                await SitOutAsync(delay, throttled, cancellationToken).ConfigureAwait(false);
            }
        }

        if (lastException is null)
            throw new InvalidOperationException($"{operationName} was given no attempt");

        ExceptionDispatchInfo.Throw(lastException);
        return default;
    }

    private static async Task SitOutAsync(TimeSpan delay, ProviderThrottledException? throttled, CancellationToken cancellationToken)
    {
        if (throttled is null || WaitsShownBy.Value is not { } shower)
        {
            await DelayAsync(delay, cancellationToken).ConfigureAwait(false);
            return;
        }

        shower.BeginProviderWait(new ProviderWait(throttled.MessengerName, TimeProvider.System.GetUtcNow() + delay));
        try
        {
            await DelayAsync(delay, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            shower.EndProviderWait();
        }
    }

    private static TimeSpan ResolveDelay(TimeSpan? requestedWait, int attempt)
    {
        // Uncapped: the caller already fails fast above the threshold, and a premature retry deepens the penalty.
        if (requestedWait is { } wait)
            return wait;

        var exponential = TimeSpan.FromSeconds(Math.Pow(2, attempt - 1));
        return exponential > MaxDelay ? MaxDelay : exponential;
    }

    /// <summary>A provider says so itself, by the exceptions all of them share: nothing here reads a provider's own
    /// errors.</summary>
    public static bool IsTransient(Exception ex) =>
        ex is IOException or TimeoutException or TransientProviderException or ProviderThrottledException;
}
