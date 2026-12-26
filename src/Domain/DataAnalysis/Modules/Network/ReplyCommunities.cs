namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

internal static class ReplyCommunities
{
    // So the ordinal id tie-break, not float noise, decides equal modularity gains.
    private const double GainTieTolerance = 1e-12;

    // Clauset–Newman–Moore; on equal gain the ordinally smallest pair wins, so the result is deterministic.
    public static (IReadOnlyList<CommunityGroup> Communities, IReadOnlyList<string> Unconnected) Detect(
        IReadOnlyList<string> nodes,
        IReadOnlyDictionary<string, SortedSet<string>> adjacency,
        IReadOnlyList<PairLink> pairs)
    {
        var connected = nodes.Where(id => adjacency[id].Count > 0).ToList();
        var (degree, totalWeight) = ComputeDegrees(nodes, pairs);
        var state = new CommunityState(connected, degree, pairs);

        while (state.ActiveCount > 1 && state.FindBestMerge(totalWeight) is { } merge)
            state.Merge(merge.Ci, merge.Cj);

        return CollectCommunities(nodes, adjacency, state, pairs);
    }

    private static (Dictionary<string, double> Degree, double TotalWeight) ComputeDegrees(
        IReadOnlyList<string> nodes, IReadOnlyList<PairLink> pairs)
    {
        var degree = nodes.ToDictionary(id => id, _ => 0.0, StringComparer.Ordinal);
        double totalWeight = 0.0;
        foreach (var pair in pairs)
        {
            double weight = pair.Total;
            degree[pair.UserAId] += weight;
            degree[pair.UserBId] += weight;
            totalWeight += weight;
        }
        return (degree, totalWeight);
    }

    private static (IReadOnlyList<CommunityGroup> Communities, IReadOnlyList<string> Unconnected) CollectCommunities(
        IReadOnlyList<string> nodes,
        IReadOnlyDictionary<string, SortedSet<string>> adjacency,
        CommunityState state,
        IReadOnlyList<PairLink> pairs)
    {
        var communities = new List<CommunityGroup>();
        var unconnected = new List<string>(nodes.Where(id => adjacency[id].Count == 0));
        foreach (var members in state.ActiveMembers)
        {
            if (members.Count <= 1)
            {
                unconnected.AddRange(members);
                continue;
            }
            var (internalReplies, outsideReplies) = ReplyCounts(members, pairs);
            communities.Add(new CommunityGroup(members, internalReplies, outsideReplies));
        }

        communities = communities
            .OrderByDescending(group => group.MemberIds.Count)
            .ThenBy(group => group.MemberIds[0], StringComparer.Ordinal)
            .ToList();
        unconnected.Sort(StringComparer.Ordinal);

        return (communities, unconnected);
    }

    private readonly record struct MergeCandidate(double Gain, string RepA, string RepB, int Ci, int Cj)
    {
        public bool IsBetterThan(MergeCandidate current)
        {
            if (Gain > current.Gain + GainTieTolerance)
                return true;
            if (Gain < current.Gain - GainTieTolerance)
                return false;

            int byA = string.CompareOrdinal(RepA, current.RepA);
            return byA < 0 || (byA == 0 && string.CompareOrdinal(RepB, current.RepB) < 0);
        }
    }

    private sealed class CommunityState
    {
        private readonly List<List<string>> _members = [];
        private readonly List<double> _degree = [];

        // Keyed by the index pair, lower index first.
        private readonly Dictionary<(int, int), double> _between;
        private readonly HashSet<int> _active;

        public CommunityState(
            IReadOnlyList<string> connected, IReadOnlyDictionary<string, double> degree, IReadOnlyList<PairLink> pairs)
        {
            var communityOf = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < connected.Count; i++)
            {
                communityOf[connected[i]] = i;
                _members.Add([connected[i]]);
                _degree.Add(degree[connected[i]]);
            }

            _between = BuildBetweenWeights(pairs, communityOf);
            _active = [.. Enumerable.Range(0, _members.Count)];
        }

        public int ActiveCount => _active.Count;

        public IEnumerable<IReadOnlyList<string>> ActiveMembers => _active.Select(c => _members[c]);

        public MergeCandidate? FindBestMerge(double totalWeight)
        {
            MergeCandidate? best = null;
            foreach (var (indexKey, weight) in _between)
            {
                var (ci, cj) = indexKey;
                if (!_active.Contains(ci) || !_active.Contains(cj))
                    continue;

                double gain = weight / totalWeight
                    - _degree[ci] * _degree[cj] / (2.0 * totalWeight * totalWeight);
                if (gain <= GainTieTolerance)
                    continue;

                // Members stay sorted, so [0] is each community's smallest id.
                var repA = _members[ci][0];
                var repB = _members[cj][0];
                if (string.CompareOrdinal(repA, repB) > 0)
                    (repA, repB) = (repB, repA);

                var candidate = new MergeCandidate(gain, repA, repB, ci, cj);
                if (best is not { } current || candidate.IsBetterThan(current))
                    best = candidate;
            }
            return best;
        }

        public void Merge(int ci, int cj)
        {
            _degree[ci] += _degree[cj];

            _members[ci].AddRange(_members[cj]);
            _members[ci].Sort(StringComparer.Ordinal);
            _members[cj].Clear();

            foreach (var other in _active)
            {
                if (other == ci || other == cj)
                    continue;
                var toOther = _between.GetValueOrDefault(cj < other ? (cj, other) : (other, cj));
                if (toOther == 0.0)
                    continue;
                var ciKey = ci < other ? (ci, other) : (other, ci);
                _between[ciKey] = _between.GetValueOrDefault(ciKey) + toOther;
                _between.Remove(cj < other ? (cj, other) : (other, cj));
            }
            _between.Remove(ci < cj ? (ci, cj) : (cj, ci));
            _active.Remove(cj);
        }

        private static Dictionary<(int, int), double> BuildBetweenWeights(
            IReadOnlyList<PairLink> pairs, Dictionary<string, int> communityOf)
        {
            var between = new Dictionary<(int, int), double>();
            foreach (var pair in pairs)
            {
                int ci = communityOf[pair.UserAId];
                int cj = communityOf[pair.UserBId];
                var indexKey = ci < cj ? (ci, cj) : (cj, ci);
                between[indexKey] = between.GetValueOrDefault(indexKey) + pair.Total;
            }
            return between;
        }
    }

    private static (int Internal, int Outside) ReplyCounts(IReadOnlyList<string> members, IReadOnlyList<PairLink> pairs)
    {
        var set = members.ToHashSet(StringComparer.Ordinal);
        int internalReplies = 0;
        int outsideReplies = 0;
        foreach (var pair in pairs)
        {
            switch (set.Contains(pair.UserAId), set.Contains(pair.UserBId))
            {
                case (true, true):
                    internalReplies += pair.Total;
                    break;
                case (true, false) or (false, true):
                    outsideReplies += pair.Total;
                    break;
            }
        }
        return (internalReplies, outsideReplies);
    }
}
