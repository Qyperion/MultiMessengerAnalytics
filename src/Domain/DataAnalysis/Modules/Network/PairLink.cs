namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

/// <summary><see cref="Balance"/>: the smaller direction over the larger, 1 = mutual, 0 = one-sided.</summary>
public sealed record PairLink(
    string UserAId, string UserBId, int AtoB, int BtoA, int Total, double Balance)
{
    public static IReadOnlyList<PairLink> FoldDirected(IEnumerable<InteractionEdge> edges)
    {
        ArgumentNullException.ThrowIfNull(edges);

        var pairs = new Dictionary<(string A, string B), (int AtoB, int BtoA)>();
        foreach (var edge in edges)
        {
            int order = string.CompareOrdinal(edge.FromUserId, edge.ToUserId);
            if (order == 0)
                continue;

            var key = order < 0 ? (edge.FromUserId, edge.ToUserId) : (edge.ToUserId, edge.FromUserId);
            var counts = pairs.GetValueOrDefault(key);
            pairs[key] = order < 0
                ? (counts.AtoB + edge.Count, counts.BtoA)
                : (counts.AtoB, counts.BtoA + edge.Count);
        }

        return pairs
            .Select(entry =>
            {
                var (a, b) = entry.Key;
                var (atob, btoa) = entry.Value;
                int max = Math.Max(atob, btoa);
                double balance = max > 0 ? (double)Math.Min(atob, btoa) / max : 0;
                return new PairLink(a, b, atob, btoa, atob + btoa, balance);
            })
            .OrderByDescending(pair => pair.Total)
            .ThenBy(pair => pair.UserAId, StringComparer.Ordinal)
            .ThenBy(pair => pair.UserBId, StringComparer.Ordinal)
            .ToList();
    }
}
