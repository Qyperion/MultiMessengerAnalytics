namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

/// <summary>Reports on the caller's thread before Report returns, where <see cref="Progress{T}"/> posts the report to the
/// thread pool and a test could assert before it arrives.</summary>
internal sealed class SynchronousProgress<T>(Action<T> report) : IProgress<T>
{
    public void Report(T value) => report(value);
}
