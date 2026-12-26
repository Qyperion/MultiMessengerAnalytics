namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

internal static class PercentageShares
{
    public static double Of(int count, int total) => total > 0 ? 100.0 * count / total : 0.0;

    public static double Of(long count, long total) => total > 0 ? 100.0 * count / total : 0.0;

    public static Dictionary<string, double> ByUserId(
        IEnumerable<string> userIds, IReadOnlyDictionary<string, int> countsByUserId, int total) =>
        userIds.ToDictionary(id => id, id => Of(countsByUserId.GetValueOrDefault(id), total), StringComparer.Ordinal);
}
