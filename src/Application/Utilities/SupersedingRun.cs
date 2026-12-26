namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>A superseded token source is cancelled but never disposed: its token may still be observed mid-flight, and
/// without <c>CancelAfter</c> it holds no timer, so nothing leaks.</summary>
public sealed class SupersedingRun
{
    private CancellationTokenSource? _latest;

    public StartedRun Start()
    {
        _latest?.Cancel();
        _latest = new CancellationTokenSource();
        return new StartedRun(_latest.Token);
    }

    /// <inheritdoc cref="StartedRun.CompleteAsync{T}"/>
    public Task<(bool Completed, T Result)> RunAsync<T>(Func<CancellationToken, Task<T>> work) => Start().CompleteAsync(work);

    public void Cancel() => _latest?.Cancel();
}

public readonly record struct StartedRun(CancellationToken Token)
{
    /// <summary>Completed is false when superseded, even after the work finished; Result is then default.</summary>
    public async Task<(bool Completed, T Result)> CompleteAsync<T>(Func<CancellationToken, Task<T>> work)
    {
        T result;
        try
        {
            result = await work(Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return (false, default!);
        }

        return Token.IsCancellationRequested ? (false, default!) : (true, result);
    }
}
