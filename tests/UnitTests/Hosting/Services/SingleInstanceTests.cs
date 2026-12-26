using AwesomeAssertions;

using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Services;

// Not async: a mutex is given back by the thread that took it.
public sealed class SingleInstanceTests : IDisposable
{
    private readonly TemporaryDirectory _folder = TemporaryDirectory.Create();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void ASecondStart_IsTurnedAway_AndAsksTheFirstToShowItself_EachTime()
    {
        // Arrange
        using var asked = new SemaphoreSlim(0);
        using var first = new RunningApp(_folder.DirectoryPath);
        first.Instance.OnShowRequested(() => asked.Release());

        for (var start = 0; start < 2; start++)
        {
            // Act
            var second = SingleInstance.Acquire(_folder.DirectoryPath, "Web");

            // Assert
            second.Should().BeNull();
            asked.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).Should().BeTrue();
        }
    }

    [Fact]
    public void AStartWhileTheFirstIsClosing_AsksItNothing_AndTakesItsPlaceOnceItHasEnded()
    {
        // Arrange
        var asked = false;
        using var first = new RunningApp(_folder.DirectoryPath);
        first.Instance.OnShowRequested(() => asked = true);
        first.Instance.StopListening();
        first.EndAfter(TimeSpan.FromSeconds(1));

        // Act
        using var next = SingleInstance.Acquire(_folder.DirectoryPath, "Web");

        // Assert
        next.Should().NotBeNull();
        asked.Should().BeFalse();
    }

    [Fact]
    public void AStartAfterTheFirstWasKilled_IsTheFirst()
    {
        // Arrange
        var killed = new Thread(() => _ = SingleInstance.Acquire(_folder.DirectoryPath, "Web"));
        killed.Start();
        killed.Join();

        // Act
        using var next = SingleInstance.Acquire(_folder.DirectoryPath, "Web");

        // Assert
        next.Should().NotBeNull();
    }

    [Fact]
    public void AnotherFolder_AndAnotherKindOfHost_AreNotInTheWay()
    {
        // Arrange
        using var other = TemporaryDirectory.Create();
        using var first = SingleInstance.Acquire(_folder.DirectoryPath, "Web");

        // Act
        using var elsewhere = SingleInstance.Acquire(other.DirectoryPath, "Web");
        using var window = SingleInstance.Acquire(_folder.DirectoryPath, "Desktop");

        // Assert
        first.Should().NotBeNull();
        elsewhere.Should().NotBeNull();
        window.Should().NotBeNull();
    }

    [Fact]
    public void AfterTheFirstHasEnded_TheNextStartIsTheFirst()
    {
        // Arrange
        SingleInstance.Acquire(_folder.DirectoryPath, "Web")!.Dispose();

        // Act
        using var next = SingleInstance.Acquire(_folder.DirectoryPath, "Web");

        // Assert
        next.Should().NotBeNull();
    }

    /// <summary>The first start, on a thread of its own as a process has: the thread that holds a mutex is given it again.</summary>
    private sealed class RunningApp : IDisposable
    {
        private readonly ManualResetEventSlim _ends = new();
        private readonly Thread _thread;
        private TimeSpan _closesFor;

        public RunningApp(string folder)
        {
            using var started = new ManualResetEventSlim();
            _thread = new Thread(() =>
            {
                using var instance = SingleInstance.Acquire(folder, "Web")!;
                Instance = instance;
                started.Set();
                _ends.Wait();
                Thread.Sleep(_closesFor);
            });
            _thread.Start();
            started.Wait();
        }

        public SingleInstance Instance { get; private set; } = null!;

        public void EndAfter(TimeSpan closing)
        {
            _closesFor = closing;
            _ends.Set();
        }

        public void Dispose()
        {
            _ends.Set();
            _thread.Join();
            _ends.Dispose();
        }
    }
}
