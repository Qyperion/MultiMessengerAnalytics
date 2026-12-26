using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Running;

using MultiMessengerAnalytics.Benchmarks.Infrastructure;

namespace MultiMessengerAnalytics.Benchmarks;

public static class Program
{
    public static void Main(string[] args)
    {
        if (args.Contains("--memory-report"))
        {
            AssemblyMemoryReport.Run();
            return;
        }

        var isVerbose = args.Contains("--verbose");

        if (isVerbose)
        {
            args = args.Where(a => a != "--verbose").ToArray();
            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
        }
        else
        {
            var config = ManualConfig.CreateEmpty()
                .AddLogger(new QuietLogger())
                .AddColumnProvider(DefaultColumnProviders.Instance)
                .AddDiagnoser(MemoryDiagnoser.Default)
                .AddColumn(RankColumn.Arabic)
                .AddExporter(DefaultExporters.Csv)
                .AddExporter(DefaultExporters.Html)
                .AddExporter(DefaultExporters.Markdown);

            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
        }
    }
}

public class QuietLogger : ILogger
{
    private static readonly string[] FilterPrefixes =
    [
        "OverheadJitting",
        "WorkloadJitting",
        "OverheadWarmup",
        "WorkloadWarmup",
        "OverheadActual",
        "WorkloadActual",
        "WorkloadResult",
        "// start dotnet",
        "// command took",
        "// Execute:",
        "// BeforeAnythingElse",
        "// BeforeActualRun",
        "// AfterActualRun",
        "// AfterAll",
        "// GC:",
        "// Threading:"
    ];

    public string Id => nameof(QuietLogger);
    public int Priority => 0;

    public void Write(LogKind logKind, string text) => WriteFiltered(text);

    public void WriteLine() => Console.WriteLine();

    public void WriteLine(LogKind logKind, string text) => WriteLineFiltered(text);

    public void Flush() { }

    private static void WriteFiltered(string text)
    {
        if (!ShouldFilter(text))
            Console.Write(text);
    }

    private static void WriteLineFiltered(string text)
    {
        if (!ShouldFilter(text))
            Console.WriteLine(text);
    }

    private static bool ShouldFilter(string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        var trimmed = text.TrimStart();
        return FilterPrefixes.Any(prefix => trimmed.StartsWith(prefix, StringComparison.Ordinal));
    }
}
