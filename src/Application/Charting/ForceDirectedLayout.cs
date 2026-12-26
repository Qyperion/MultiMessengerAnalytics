namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>Deterministic Fruchterman–Reingold: ECharts' own force layout starts from random positions and lets nodes
/// drift past the canvas.</summary>
public static class ForceDirectedLayout
{
    private const int Iterations = 500;
    private const double SpacingFactor = 0.8;
    private const double InitialStep = 0.1;
    private const double Cooling = 0.99;
    private const double Gravity = 1;

    // An unlinked node feels only repulsion; a weaker pull leaves it at the frame edge, a wide gap from the rest.
    private const double IsolatedNodeGravityFactor = 10;

    private const double InitialRadiusShare = 0.35;

    /// <summary>Between neighbors of a row, in frame heights.</summary>
    private const double MaxRowStep = 1;

    /// <summary>So even a coinciding pair has a direction.</summary>
    private const double MinDistance = 0.01;

    private const double Epsilon = 1e-9;
    private const double BaseLinkStrength = 0.5;

    private const int SeparationPasses = 400;

    /// <summary>Positions in [0, <paramref name="aspect"/>] × [0, 1], one per node index.</summary>
    public static IReadOnlyList<GraphPoint> Arrange(int nodeCount, IReadOnlyList<GraphLink> links, double aspect)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(aspect);

        if (nodeCount == 0)
            return [];
        if (nodeCount == 1)
            return [new GraphPoint(aspect / 2, 0.5)];

        var (x, y) = InitialCircle(nodeCount, aspect);
        var degree = Degrees(nodeCount, links);
        double maxWeight = links.Count == 0 ? 1 : Math.Max(1, links.Max(link => link.Weight));
        double spacing = SpacingFactor * Math.Sqrt(aspect / nodeCount);
        double step = InitialStep;
        var dx = new double[nodeCount];
        var dy = new double[nodeCount];

        for (int iteration = 0; iteration < Iterations; iteration++)
        {
            Array.Clear(dx);
            Array.Clear(dy);
            ApplyRepulsion(x, y, dx, dy, spacing);
            ApplyAttraction(x, y, dx, dy, links, spacing, maxWeight);
            ApplyGravityAndMove(x, y, dx, dy, degree, aspect, step);
            step *= Cooling;
        }

        bool isFlat = x.Max() - x.Min() < Epsilon || y.Max() - y.Min() < Epsilon;
        return isFlat ? Rows(x, links, aspect) : Stretch(x, y, aspect);
    }

    /// <summary>Pushes apart the nodes whose boxes overlap, each pair along the axis it overlaps less, so no symbol or
    /// label covers another where the frame has room; the positions stay in the frame.</summary>
    /// <param name="positions">As <see cref="Arrange"/> gives them.</param>
    /// <param name="frameHeightPx">The frame's height on screen, which turns the boxes' pixels into layout units.</param>
    public static IReadOnlyList<GraphPoint> Separate(
        IReadOnlyList<GraphPoint> positions, IReadOnlyList<NodeBox> boxes, double aspect, double frameHeightPx, double gapPx)
    {
        if (boxes.Count != positions.Count)
            throw new ArgumentException("Every position needs its box.", nameof(boxes));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(aspect);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameHeightPx);

        double frameWidthPx = aspect * frameHeightPx;
        var x = positions.Select(point => point.X * frameHeightPx).ToArray();
        var y = positions.Select(point => point.Y * frameHeightPx).ToArray();

        for (int pass = 0; pass < SeparationPasses && PushApart(x, y, boxes, gapPx); pass++)
        {
            for (int i = 0; i < x.Length; i++)
            {
                x[i] = Math.Clamp(x[i], 0, frameWidthPx);
                y[i] = Math.Clamp(y[i], 0, frameHeightPx);
            }
        }

        return [.. x.Select((_, i) => new GraphPoint(x[i] / frameHeightPx, y[i] / frameHeightPx))];
    }

    private static bool PushApart(double[] x, double[] y, IReadOnlyList<NodeBox> boxes, double gapPx)
    {
        bool moved = false;
        for (int i = 0; i < x.Length; i++)
        {
            for (int j = i + 1; j < x.Length; j++)
            {
                double overlapX = Math.Min(x[i] + boxes[i].Right, x[j] + boxes[j].Right)
                    - Math.Max(x[i] - boxes[i].Left, x[j] - boxes[j].Left) + gapPx;
                double overlapY = Math.Min(y[i] + boxes[i].Bottom, y[j] + boxes[j].Bottom)
                    - Math.Max(y[i] - boxes[i].Top, y[j] - boxes[j].Top) + gapPx;
                if (overlapX <= 0 || overlapY <= 0)
                    continue;

                moved = true;
                if (overlapX < overlapY)
                {
                    double shift = (x[i] <= x[j] ? overlapX : -overlapX) / 2;
                    x[i] -= shift;
                    x[j] += shift;
                }
                else
                {
                    double shift = (y[i] <= y[j] ? overlapY : -overlapY) / 2;
                    y[i] -= shift;
                    y[j] += shift;
                }
            }
        }

        return moved;
    }

    private static (double[] X, double[] Y) InitialCircle(int nodeCount, double aspect)
    {
        var x = new double[nodeCount];
        var y = new double[nodeCount];
        for (int i = 0; i < nodeCount; i++)
        {
            double angle = 2 * Math.PI * i / nodeCount;
            x[i] = aspect / 2 + InitialRadiusShare * aspect * Math.Cos(angle);
            y[i] = 0.5 + InitialRadiusShare * Math.Sin(angle);
        }

        return (x, y);
    }

    private static int[] Degrees(int nodeCount, IReadOnlyList<GraphLink> links)
    {
        var degree = new int[nodeCount];
        foreach (var link in links)
        {
            degree[link.Source]++;
            degree[link.Target]++;
        }

        return degree;
    }

    private static void ApplyRepulsion(double[] x, double[] y, double[] dx, double[] dy, double spacing)
    {
        for (int i = 0; i < x.Length; i++)
        {
            for (int j = i + 1; j < x.Length; j++)
            {
                var (ux, uy, distance) = Direction(x[i] - x[j], y[i] - y[j]);
                double force = spacing * spacing / distance;
                dx[i] += ux * force;
                dy[i] += uy * force;
                dx[j] -= ux * force;
                dy[j] -= uy * force;
            }
        }
    }

    private static void ApplyAttraction(
        double[] x, double[] y, double[] dx, double[] dy, IReadOnlyList<GraphLink> links, double spacing, double maxWeight)
    {
        foreach (var link in links)
        {
            var (ux, uy, distance) = Direction(x[link.Source] - x[link.Target], y[link.Source] - y[link.Target]);
            double strength = BaseLinkStrength + (1 - BaseLinkStrength) * Math.Log(1 + link.Weight) / Math.Log(1 + maxWeight);
            double force = distance * distance / spacing * strength;
            dx[link.Source] -= ux * force;
            dy[link.Source] -= uy * force;
            dx[link.Target] += ux * force;
            dy[link.Target] += uy * force;
        }
    }

    private static void ApplyGravityAndMove(
        double[] x, double[] y, double[] dx, double[] dy, int[] degree, double aspect, double step)
    {
        for (int i = 0; i < x.Length; i++)
        {
            double gravity = degree[i] == 0 ? Gravity * IsolatedNodeGravityFactor : Gravity;
            dx[i] += (aspect / 2 - x[i]) * gravity / aspect;
            dy[i] += (0.5 - y[i]) * gravity;

            double length = Math.Max(Math.Sqrt(dx[i] * dx[i] + dy[i] * dy[i]), Epsilon);
            double move = Math.Min(length, step);
            x[i] = Math.Clamp(x[i] + dx[i] / length * move, 0, aspect);
            y[i] = Math.Clamp(y[i] + dy[i] / length * move, 0, 1);
        }
    }

    private static (double X, double Y, double Distance) Direction(double deltaX, double deltaY)
    {
        double distance = Math.Max(Math.Sqrt(deltaX * deltaX + deltaY * deltaY), MinDistance);
        return (deltaX / distance, deltaY / distance, distance);
    }

    private static IReadOnlyList<GraphPoint> Stretch(double[] x, double[] y, double aspect)
    {
        double minX = x.Min(), maxX = x.Max(), minY = y.Min(), maxY = y.Max();
        double width = maxX - minX, height = maxY - minY;
        return [.. x.Select((_, i) => new GraphPoint((x[i] - minX) / width * aspect, (y[i] - minY) / height))];
    }

    /// <summary>The forces leave a chain or a few separate pairs on one line, where nothing tells whose neighbor is whose:
    /// each linked part takes a row of its own instead.</summary>
    private static GraphPoint[] Rows(double[] x, IReadOnlyList<GraphLink> links, double aspect)
    {
        var rows = LinkedParts(x.Length, links);
        var points = new GraphPoint[x.Length];
        for (int row = 0; row < rows.Count; row++)
        {
            int[] nodes = [.. rows[row].OrderBy(node => x[node])];
            double step = Math.Min(MaxRowStep, aspect / Math.Max(1, nodes.Length - 1));
            for (int place = 0; place < nodes.Length; place++)
                points[nodes[place]] = new GraphPoint(aspect / 2 + (place - (nodes.Length - 1) / 2.0) * step, (row + 0.5) / rows.Count);
        }

        return points;
    }

    private static List<List<int>> LinkedParts(int nodeCount, IReadOnlyList<GraphLink> links)
    {
        var neighbors = links
            .SelectMany(link => new[] { (Node: link.Source, Neighbor: link.Target), (Node: link.Target, Neighbor: link.Source) })
            .ToLookup(link => link.Node, link => link.Neighbor);
        var parts = new List<List<int>>();
        var placed = new HashSet<int>();
        for (int first = 0; first < nodeCount; first++)
        {
            if (!placed.Add(first))
                continue;

            List<int> part = [first];
            for (int next = 0; next < part.Count; next++)
                part.AddRange(neighbors[part[next]].Where(placed.Add));
            parts.Add(part);
        }

        return parts;
    }
}

public readonly record struct GraphPoint(double X, double Y);

public readonly record struct GraphLink(int Source, int Target, int Weight);

/// <summary>Pixels from a node's center to each edge of its symbol and label.</summary>
public readonly record struct NodeBox(double Left, double Right, double Top, double Bottom)
{
    public static NodeBox Symbol(double sizePx) => new(sizePx / 2, sizePx / 2, sizePx / 2, sizePx / 2);
}
