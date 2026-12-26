using MultiMessengerAnalytics.E2ETests.Infrastructure;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.E2ETests.Invariants;

/// <summary>The host's output from a point on: the errors and exceptions it logged, read in parts. Warnings without an
/// exception, such as a request that comes before sign-in, are the host's ordinary talk and stay out.</summary>
public sealed partial class HostLog(AppHost host)
{
    private const int DetailLength = 300;

    private int _read = host.OutputCount;

    public IReadOnlyList<Violation> Take(string where)
    {
        var lines = host.OutputFrom(_read);
        _read += lines.Count;

        var found = new List<Violation>();
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var record = RecordStart().Match(line);
            if (!record.Success)
            {
                if (line.Contains("Unhandled exception", StringComparison.OrdinalIgnoreCase))
                    found.Add(new Violation(Invariant.Server, where, Shorten(line)));
                continue;
            }

            var level = record.Groups["level"].Value;
            var carriesException = index + 1 < lines.Count && !RecordStart().IsMatch(lines[index + 1]) && lines[index + 1].Length > 0;
            if (level is "ERR" or "FTL" || (level == "WRN" && carriesException))
            {
                var exception = carriesException ? $" — {lines[index + 1].Trim()}" : string.Empty;
                found.Add(new Violation(Invariant.Server, where, Shorten(line + exception)));
            }
        }

        return found;
    }

    private static string Shorten(string text) => text.Length <= DetailLength ? text : text[..DetailLength] + "…";

    [GeneratedRegex(@"^\[\d{4}-\d{2}-\d{2} [\d:.]+ (?<level>[A-Z]{3})\]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RecordStart();
}
