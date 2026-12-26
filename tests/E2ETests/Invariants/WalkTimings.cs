using MultiMessengerAnalytics.E2ETests.Infrastructure;

using System.Globalization;

namespace MultiMessengerAnalytics.E2ETests.Invariants;

/// <summary>How long each state of the walks took to settle and be checked, one line per state in a file beside the
/// host's output: where the run spends its time.</summary>
internal static class WalkTimings
{
    private static readonly Lock Gate = new();

    private static readonly Lazy<string> File = new(() =>
    {
        Directory.CreateDirectory(E2EPaths.Artifacts);
        return Path.Combine(E2EPaths.Artifacts, string.Create(CultureInfo.InvariantCulture, $"timings-{DateTime.Now:yyyyMMdd-HHmmss}.tsv"));
    });

    public static void Record(string scope, string where, TimeSpan took)
    {
        var line = string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:HH:mm:ss.fff}\t{took.TotalMilliseconds:0}\t{scope}\t{where}{Environment.NewLine}");
        lock (Gate)
            System.IO.File.AppendAllText(File.Value, line);
    }
}
