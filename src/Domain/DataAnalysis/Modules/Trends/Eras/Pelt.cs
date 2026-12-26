namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

/// <summary>Pruned exact linear time search for the changes of mean that cost least (Killick, Fearnhead and Eckley,
/// 2012). A segment costs the squared distance of its values to its own means, summed over the measures; a missing
/// value costs nothing, so a measure the steps often lack only weighs less.</summary>
internal static class Pelt
{
    /// <param name="values">By measure, then by step; every measure has the same number of steps.</param>
    /// <returns>The first step of every segment but the first, ascending.</returns>
    public static IReadOnlyList<int> ChangePoints(double?[][] values, int minSegment, double penalty)
    {
        int steps = values.Length == 0 ? 0 : values[0].Length;
        if (steps < 2 * minSegment)
            return [];

        var sums = new SegmentSums(values, steps);

        var best = new double[steps + 1];
        Array.Fill(best, double.PositiveInfinity);
        best[0] = -penalty;
        var previous = new int[steps + 1];
        var candidates = new List<int> { 0 };

        for (int end = minSegment; end <= steps; end++)
        {
            int newest = end - minSegment;
            if (newest > 0 && !double.IsPositiveInfinity(best[newest]))
            {
                // A start already behind the best way to reach a step can never catch up at an end a whole segment past
                // that step: splitting a segment never raises its cost. Against a nearer end the step cannot start the
                // last segment, so the check waits for the step to be a whole segment behind.
                double reached = best[newest];
                candidates.RemoveAll(start => best[start] + sums.Cost(start, newest) > reached);
                candidates.Add(newest);
            }

            foreach (int start in candidates)
            {
                double cost = best[start] + sums.Cost(start, end) + penalty;
                if (cost < best[end])
                {
                    best[end] = cost;
                    previous[end] = start;
                }
            }
        }

        var changes = new List<int>();
        for (int at = previous[steps]; at > 0; at = previous[at])
            changes.Add(at);
        changes.Reverse();
        return changes;
    }

    /// <param name="first">Inclusive.</param>
    /// <param name="end">Exclusive.</param>
    /// <returns>The first step of the second of the two segments, each at least <paramref name="minSegment"/> long,
    /// that split the stretch at least cost; null where the stretch is too short to split.</returns>
    public static int? BestCut(double?[][] values, int first, int end, int minSegment)
    {
        if (values.Length == 0 || end - first < 2 * minSegment)
            return null;

        var sums = new SegmentSums(values, values[0].Length);
        return Enumerable.Range(first + minSegment, end - first - 2 * minSegment + 1)
            .MinBy(cut => sums.Cost(first, cut) + sums.Cost(cut, end));
    }

    private sealed class SegmentSums
    {
        private readonly double[][] _sum;
        private readonly double[][] _sumOfSquares;
        private readonly int[][] _count;

        public SegmentSums(double?[][] values, int steps)
        {
            _sum = new double[values.Length][];
            _sumOfSquares = new double[values.Length][];
            _count = new int[values.Length][];

            for (int measure = 0; measure < values.Length; measure++)
            {
                var sum = _sum[measure] = new double[steps + 1];
                var squares = _sumOfSquares[measure] = new double[steps + 1];
                var count = _count[measure] = new int[steps + 1];
                for (int step = 0; step < steps; step++)
                {
                    double value = values[measure][step] ?? 0;
                    bool known = values[measure][step] is not null;
                    sum[step + 1] = sum[step] + value;
                    squares[step + 1] = squares[step] + value * value;
                    count[step + 1] = count[step] + (known ? 1 : 0);
                }
            }
        }

        /// <param name="start">Inclusive.</param>
        /// <param name="end">Exclusive.</param>
        public double Cost(int start, int end)
        {
            double cost = 0;
            for (int measure = 0; measure < _sum.Length; measure++)
            {
                int count = _count[measure][end] - _count[measure][start];
                if (count == 0)
                    continue;

                double sum = _sum[measure][end] - _sum[measure][start];
                double squares = _sumOfSquares[measure][end] - _sumOfSquares[measure][start];
                cost += Math.Max(0, squares - sum * sum / count);
            }

            return cost;
        }
    }
}
