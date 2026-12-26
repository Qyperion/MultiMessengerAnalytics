namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class DisposableFakeDataProvider : FakeDataProvider, IDisposable
{
    private int _disposedCount;

    public int DisposedCount => Volatile.Read(ref _disposedCount);

    public void Dispose() => Interlocked.Increment(ref _disposedCount);
}
