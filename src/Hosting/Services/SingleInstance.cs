using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace MultiMessengerAnalytics.Hosting.Services;

/// <summary>One running host of a kind per data folder: two would want the same port, and two windows the same browser
/// profile. A second start only asks the first to show itself, or takes its place once it has closed. Hosts of different
/// kinds share a folder.</summary>
public sealed class SingleInstance : IDisposable
{
    private const uint AnyProcess = 0xFFFFFFFF;

    // The first app answers nobody while it is starting, nor while it is closing, which takes up to 30 seconds: a load on its
    // way ends its step first.
    private static readonly TimeSpan FirstAppTimeout = TimeSpan.FromSeconds(40);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(500);

    // By default macOS and Linux show a lock only to the terminal it was taken in.
    private static readonly NamedWaitHandleOptions OfThisUser = new() { CurrentUserOnly = true, CurrentSessionOnly = false };

    private readonly Mutex _mutex;
    private readonly string _pipe;
    private readonly CancellationTokenSource _stopped = new();

    private SingleInstance(Mutex mutex, string pipe)
    {
        _mutex = mutex;
        _pipe = pipe;
    }

    /// <param name="host">The kind, in a word.</param>
    /// <returns>Null when the data folder already has such a host: that one has been asked to come forward.</returns>
    public static SingleInstance? Acquire(string dataFolder, string host)
    {
        var folder = Path.GetFullPath(dataFolder);
        if (!OperatingSystem.IsLinux())
            folder = folder.ToUpperInvariant();
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder)))[..16];

        // Short: on macOS the pipe is a file under a long temporary folder, and such a path ends at 104 characters.
        var pipe = $"MMA.{host}.{key}";

        var mutex = new Mutex(initiallyOwned: true, $"MultiMessengerAnalytics.{host}.{key}", OfThisUser, out var isOurs);
        var waited = Stopwatch.StartNew();
        while (!isOurs && !RequestShow(pipe) && waited.Elapsed < FirstAppTimeout)
            isOurs = TryTake(mutex);

        if (isOurs)
            return new SingleInstance(mutex, pipe);

        mutex.Dispose();
        return null;
    }

    public void OnShowRequested(Action show) => _ = Task.Run(async () =>
    {
        while (!_stopped.IsCancellationRequested)
        {
            var requests = new NamedPipeServerStream(_pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await using (requests.ConfigureAwait(false))
            {
                try
                {
                    await requests.WaitForConnectionAsync(_stopped.Token).ConfigureAwait(false);

                    // Until the other side has closed: it still checks whose pipe this is, and fails on one that is gone.
                    _ = await requests.ReadAsync(new byte[1], _stopped.Token).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    // The other side has closed already: it has asked all the same.
                }
            }

            show();
        }
    });

    /// <summary>Once the app is closing there is nothing to show: a start from now on waits for its end.</summary>
    public void StopListening() => _stopped.Cancel();

    public void Dispose()
    {
        StopListening();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
        _stopped.Dispose();
    }

    private static bool TryTake(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne(RetryInterval);
        }
        catch (AbandonedMutexException)
        {
            // The first app was killed: its place is free all the same.
            return true;
        }
    }

    /// <returns>Whether the first app has heard it.</returns>
    private static bool RequestShow(string pipe)
    {
        // Windows lets a window come to the front only when the program the user has just started allows it to.
        if (OperatingSystem.IsWindows())
            _ = AllowSetForegroundWindow(AnyProcess);

        try
        {
            using var request = new NamedPipeClientStream(".", pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            request.Connect(RetryInterval);
            return true;
        }
        catch (Exception exception) when (exception is TimeoutException or IOException or UnauthorizedAccessException)
        {
            // Nobody listens yet, or no longer; an administrator's app refuses.
            return false;
        }
    }

    [DllImport("user32.dll")]
    private static extern int AllowSetForegroundWindow(uint processId);
}
