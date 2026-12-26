namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

internal static class ReplyBetweenness
{
    // Brandes; (n-1)(n-2) folds in the ×2 an undirected accumulation double-counts, so every value lands in [0,1].
    public static IReadOnlyDictionary<string, double> Of(
        IReadOnlyList<string> nodes, IReadOnlyDictionary<string, SortedSet<string>> adjacency)
    {
        var betweenness = nodes.ToDictionary(id => id, _ => 0.0, StringComparer.Ordinal);

        foreach (var source in nodes)
        {
            var stack = new Stack<string>();
            var predecessors = nodes.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
            var pathCount = nodes.ToDictionary(id => id, _ => 0.0, StringComparer.Ordinal);
            var distance = nodes.ToDictionary(id => id, _ => -1, StringComparer.Ordinal);

            pathCount[source] = 1.0;
            distance[source] = 0;
            var queue = new Queue<string>();
            queue.Enqueue(source);

            while (queue.Count > 0)
            {
                var v = queue.Dequeue();
                stack.Push(v);
                foreach (var w in adjacency[v])
                {
                    if (distance[w] < 0)
                    {
                        distance[w] = distance[v] + 1;
                        queue.Enqueue(w);
                    }
                    if (distance[w] == distance[v] + 1)
                    {
                        pathCount[w] += pathCount[v];
                        predecessors[w].Add(v);
                    }
                }
            }

            var dependency = nodes.ToDictionary(id => id, _ => 0.0, StringComparer.Ordinal);
            while (stack.Count > 0)
            {
                var w = stack.Pop();
                foreach (var v in predecessors[w])
                    dependency[v] += pathCount[v] / pathCount[w] * (1.0 + dependency[w]);
                if (!string.Equals(w, source, StringComparison.Ordinal))
                    betweenness[w] += dependency[w];
            }
        }

        int n = nodes.Count;
        double scale = n > 2 ? 1.0 / ((n - 1) * (n - 2)) : 0.0;
        foreach (var id in nodes)
            betweenness[id] *= scale;

        return betweenness;
    }
}
