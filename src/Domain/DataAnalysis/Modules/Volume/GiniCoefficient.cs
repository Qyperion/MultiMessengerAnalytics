namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

/// <summary>Callers pre-sort ascending with their own tie-break; the walk never reorders.</summary>
internal static class GiniCoefficient
{
    /// <summary>0 for fewer than two counts or a total of nothing.</summary>
    public static double OfAscendingCounts(IReadOnlyList<long> ascendingCounts)
    {
        int n = ascendingCounts.Count;
        long total = ascendingCounts.Sum();
        if (n < 2 || total == 0)
            return 0;

        // Gini = Σ (2i − n − 1)·xᵢ / (n·Σxᵢ), i one-indexed over the ascending counts.
        double weightedSum = 0;
        for (int i = 0; i < n; i++)
            weightedSum += (2L * (i + 1) - n - 1) * ascendingCounts[i];
        return weightedSum / ((double)n * total);
    }
}
