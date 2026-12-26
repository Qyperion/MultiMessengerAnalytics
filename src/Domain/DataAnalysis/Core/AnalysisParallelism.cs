namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Leaves one core free so concurrent Blazor circuits analyzing at once don't saturate every core.</summary>
internal static class AnalysisParallelism
{
    public static ParallelOptions For(CancellationToken cancellationToken) => new()
    {
        CancellationToken = cancellationToken,
        MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1),
    };
}
