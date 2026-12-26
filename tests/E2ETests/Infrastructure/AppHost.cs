using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A host project, started as its own process over a data folder of its own, on a free port of the loopback:
/// the Web host once for the test run, the test host with the made-up live messenger once for the classes that ask for
/// it (<see cref="SyntheticHost"/>), and one more of either for a class whose sign-in depends on the sessions a host holds
/// (<see cref="OwnHostPage"/>), and the demo over a folder prepared for it (<see cref="DemoHostPage"/>). Its output goes to
/// a file under the test results and stays readable here.</summary>
public sealed class AppHost : IAsyncLifetime
{
    /// <summary>Debug where nothing says otherwise; the host is run as built, never built here.</summary>
    public const string ConfigurationVariable = "E2E_CONFIGURATION";

    private const int TailLines = 40;

    // Chrome opens no page on these (ERR_UNSAFE_PORT; net/base/port_util.cc lists them), and Windows may hand one out as
    // free. Its list also holds ports below 1024, which no system does.
    private static readonly HashSet<int> PortsChromeRefuses =
        [1719, 1720, 1723, 2049, 3659, 4045, 5060, 5061, 6000, 6566, 6665, 6666, 6667, 6668, 6669, 6697, 10080];

    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ConnectAttempt = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ConnectRetryPause = TimeSpan.FromMilliseconds(250);

    // A run killed outright leaves its folder behind; one this old belongs to no run still going.
    private static readonly TimeSpan AbandonedAfter = TimeSpan.FromDays(1);

    // About and Settings print the folder, and a dotted name would read like a type name leaking into the text.
    private static readonly string DataDirectories = Path.Combine(Path.GetTempPath(), "MultiMessengerAnalytics-E2E");

    private readonly HostProject _project;
    private readonly IReadOnlyDictionary<string, string> _environment;
    private readonly Func<string, Task>? _fillDataDirectory;
    private readonly List<string> _output = [];
    private readonly Lock _logLock = new();
    private readonly DateTime _started = DateTime.Now;
    private Process? _process;
    private StreamWriter? _log;
    private KillOnCloseJob? _job;
    private Uri? _address;

    /// <summary>The Web host: an assembly fixture needs a constructor of its own.</summary>
    public AppHost()
        : this(HostProject.Web)
    {
    }

    /// <param name="environment">What the host is started with beside its data folder.</param>
    /// <param name="fillDataDirectory">Given the empty data folder before the host starts.</param>
    internal AppHost(HostProject project, IReadOnlyDictionary<string, string>? environment = null, Func<string, Task>? fillDataDirectory = null)
    {
        _project = project;
        _environment = environment ?? ReadOnlyDictionary<string, string>.Empty;
        _fillDataDirectory = fillDataDirectory;
    }

    public Uri Address => _address ?? throw new InvalidOperationException(E2ESwitch.SkipReason);

    public string DataDirectory { get; } = Path.Combine(DataDirectories, Guid.NewGuid().ToString("N"));

    public string LogPath => Path.Combine(
        E2EPaths.Artifacts, string.Create(CultureInfo.InvariantCulture, $"host-{_started:yyyyMMdd-HHmmss}-{Path.GetFileName(DataDirectory)[..6]}.log"));

    /// <summary>What the host has written so far, standard output and errors in the order they came.</summary>
    public IReadOnlyList<string> Output => OutputFrom(0);

    public int OutputCount
    {
        get
        {
            lock (_logLock)
                return _output.Count;
        }
    }

    /// <summary>The lines written after the first <paramref name="start"/> ones.</summary>
    public IReadOnlyList<string> OutputFrom(int start)
    {
        lock (_logLock)
            return start >= _output.Count ? [] : _output.GetRange(start, _output.Count - start);
    }

    public async ValueTask InitializeAsync()
    {
        if (!E2ESwitch.IsOn)
            return;

        DeleteAbandonedDataDirectories();
        Directory.CreateDirectory(DataDirectory);
        if (_fillDataDirectory is not null)
            await _fillDataDirectory(DataDirectory);
        Directory.CreateDirectory(E2EPaths.Artifacts);
        _log = new StreamWriter(LogPath) { AutoFlush = true };

        var port = FreeLoopbackPort();
        var address = new Uri(string.Create(CultureInfo.InvariantCulture, $"http://127.0.0.1:{port}/"));
        Start(address);
        AppDomain.CurrentDomain.ProcessExit += StopOnExit;
        await WaitUntilListeningAsync(port);
        _address = address;
    }

    /// <summary>Stops the host and starts it again over the same data folder at the same address, as a restart of the
    /// app does: what it kept on disk stays, what it held in memory is gone.</summary>
    public async Task RestartAsync()
    {
        var address = Address;
        Stop();
        await WaitUntilPortClosedAsync(address.Port);
        Start(address);
        await WaitUntilListeningAsync(address.Port);
    }

    public ValueTask DisposeAsync()
    {
        AppDomain.CurrentDomain.ProcessExit -= StopOnExit;
        Stop();
        if (OperatingSystem.IsWindows())
            _job?.Dispose();
        lock (_logLock)
            _log?.Dispose();

        return DeleteDataDirectoryAsync();
    }

    private static string Configuration =>
        Environment.GetEnvironmentVariable(ConfigurationVariable) is { Length: > 0 } configuration ? configuration : "Debug";

    private static int FreeLoopbackPort()
    {
        while (true)
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            if (!PortsChromeRefuses.Contains(port))
                return port;
        }
    }

    private void Start(Uri address)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = E2EPaths.Repository,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        string[] arguments =
        [
            "run", "--project", Path.Combine(E2EPaths.Repository, _project.ProjectFile), "--no-build",
            "--configuration", Configuration, "--launch-profile", _project.LaunchProfile,
            "--", "--urls", address.GetLeftPart(UriPartial.Authority),
        ];
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        start.Environment["Storage__RootDirectory"] = DataDirectory;
        foreach (var (name, value) in _environment)
            start.Environment[name] = value;

        if (OperatingSystem.IsWindows())
            _job ??= new KillOnCloseJob();

        _process = new Process { StartInfo = start };
        _process.OutputDataReceived += (_, line) => Record(line.Data);
        _process.ErrorDataReceived += (_, line) => Record(line.Data);
        _process.Start();
        if (OperatingSystem.IsWindows())
            _job?.Add(_process);
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    private void Record(string? line)
    {
        if (line is null)
            return;

        lock (_logLock)
        {
            _output.Add(line);
            _log?.WriteLine(line);
        }
    }

    private async Task WaitUntilListeningAsync(int port)
    {
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < StartTimeout)
        {
            if (_process is { HasExited: true } process)
                throw new InvalidOperationException($"The host exited with code {process.ExitCode} before it listened on port {port}.{Tail()}");

            using var client = new TcpClient();
            using var attempt = new CancellationTokenSource(ConnectAttempt);
            try
            {
                await client.ConnectAsync(IPAddress.Loopback, port, attempt.Token);
                return;
            }
            catch (Exception exception) when (exception is SocketException or OperationCanceledException)
            {
                await Task.Delay(ConnectRetryPause, TestContext.Current.CancellationToken);
            }
        }

        throw new TimeoutException($"The host did not listen on port {port} within {StartTimeout.TotalSeconds:0} s.{Tail()}");
    }

    // On Linux the host that `dotnet run` started dies a moment after it: until then the port still answers, so the new
    // host could not listen on it and a check of the port would find the old one.
    private static async Task WaitUntilPortClosedAsync(int port)
    {
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < StopTimeout)
        {
            using var client = new TcpClient();
            using var attempt = new CancellationTokenSource(ConnectAttempt);
            try
            {
                await client.ConnectAsync(IPAddress.Loopback, port, attempt.Token);
            }
            catch (Exception exception) when (exception is SocketException or OperationCanceledException)
            {
                return;
            }

            await Task.Delay(ConnectRetryPause, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"The stopped host still listened on port {port} after {StopTimeout.TotalSeconds:0} s.");
    }

    private string Tail() =>
        $"{Environment.NewLine}Its output ({LogPath}) ends with:{Environment.NewLine}{string.Join(Environment.NewLine, Output.TakeLast(TailLines))}";

    private void StopOnExit(object? sender, EventArgs e) => Stop();

    private void Stop()
    {
        if (_process is not { } process)
            return;

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(StopTimeout);
            }
        }
        catch (InvalidOperationException)
        {
            // Exited between the check and the kill.
        }

        process.Dispose();
        _process = null;
    }

    private static void DeleteAbandonedDataDirectories()
    {
        if (!Directory.Exists(DataDirectories))
            return;

        foreach (var directory in new DirectoryInfo(DataDirectories).EnumerateDirectories())
        {
            if (DateTime.UtcNow - directory.LastWriteTimeUtc < AbandonedAfter)
                continue;

            try
            {
                directory.Delete(recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Still held by a host that outlived its run: the next run tries again.
            }
        }
    }

    // The host's own process may still be closing its database files when the one that ran it has exited.
    private async ValueTask DeleteDataDirectoryAsync()
    {
        var waited = Stopwatch.StartNew();
        while (Directory.Exists(DataDirectory))
        {
            try
            {
                Directory.Delete(DataDirectory, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && waited.Elapsed < StopTimeout)
            {
                await Task.Delay(ConnectRetryPause);
            }
        }
    }
}
