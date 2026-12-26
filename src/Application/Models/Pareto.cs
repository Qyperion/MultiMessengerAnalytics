using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record ParetoItem(string Name, double Value, string Color);

/// <param name="CumulativeShare">0..100: this bar and every bar before it, of the whole.</param>
/// <param name="IsRest">The last bar of a folded chart: every contributor past the kept ones, together.</param>
public sealed record ParetoBar(string Name, double Value, string Color, double CumulativeShare, bool IsRest = false);

/// <summary>The contributors biggest first, each with the running share of the whole up to it.</summary>
/// <param name="MajorityCount">How many of the biggest bars it takes to reach <see cref="MajorityShare"/>.</param>
public sealed record Pareto(IReadOnlyList<ParetoBar> Bars, double Total, int MajorityCount)
{
    /// <summary>The share the Pareto principle is named after.</summary>
    public const double MajorityShare = 80;

    public static Pareto Empty { get; } = new([], 0, 0);

    /// <summary>Every contributor, those a folded tail holds included.</summary>
    public int ContributorCount { get; private init; } = Bars.Count;

    /// <summary>One contributor is the whole by itself: there is no concentration to read.</summary>
    public bool HasSpread => Bars.Count > 1;

    /// <summary>The bar the cumulative line reaches <see cref="MajorityShare"/> on.</summary>
    public ParetoBar? MajorityBar => MajorityCount > 0 ? Bars[MajorityCount - 1] : null;

    /// <summary>The share the bars with a name reach together, on a chart whose tail is folded; null on a whole one.</summary>
    public double? NamedShare => Bars is [.., var lastNamed, { IsRest: true }] ? lastNamed.CumulativeShare : null;

    /// <param name="contributor">Who a bar is, in the singular: "member".</param>
    /// <param name="carried">What a few carry when the mark comes early: "the conversation".</param>
    public static string Reading(string contributor, string carried) =>
        $"Reading: a bar is one {contributor}'s messages, the busiest first; the line adds their shares up from the left. The " +
        $"mark is where the line reaches {NumberFormat.Integer(MajorityShare)}% — the fewer {contributor}s it takes, the more " +
        $"a few carry {carried}.";

    /// <param name="contributor">In the singular: "member".</param>
    /// <param name="verbOfOne">What the contributors do with the share, said of one: "writes"; of more: "write".</param>
    public string MajorityLabel(string contributor, string verbOfOne, string verbOfMore) =>
        $"{NumberFormat.Integer(MajorityCount)} of {NumberFormat.Quantity(ContributorCount, contributor)} "
        + $"{(MajorityCount == 1 ? verbOfOne : verbOfMore)} {NumberFormat.Integer(MajorityShare)}%";

    /// <summary>Contributors of nothing are left out; equal values keep the order they came in. A bar's name is its
    /// place on the chart's axis, so a name that repeats gets a number.</summary>
    public static Pareto Of(IEnumerable<ParetoItem> items)
    {
        var ordered = items.Where(item => item.Value > 0).OrderByDescending(item => item.Value).ToList();
        if (ordered.Count == 0)
            return Empty;

        double total = ordered.Sum(item => item.Value);
        var bars = new List<ParetoBar>(ordered.Count);
        var timesNamed = new Dictionary<string, int>(StringComparer.Ordinal);
        double running = 0;
        int majorityCount = 0;
        foreach (var item in ordered)
        {
            running += item.Value;
            // The last bar closes the whole whatever the rounding of the sum.
            double cumulative = bars.Count == ordered.Count - 1 ? 100 : running / total * 100;
            int named = timesNamed[item.Name] = timesNamed.GetValueOrDefault(item.Name) + 1;
            bars.Add(new ParetoBar(named == 1 ? item.Name : $"{item.Name} ({named})", item.Value, item.Color, cumulative));
            if (majorityCount == 0 && cumulative >= MajorityShare)
                majorityCount = bars.Count;
        }

        return new Pareto(bars, total, majorityCount);
    }

    /// <summary>For more contributors than a chart can name: keeps the bars up to the one the line reaches
    /// <paramref name="keptShare"/> on, <paramref name="mostBars"/> at most, and stacks the rest into one last bar.
    /// The bar of the majority share is always kept; a chart of <paramref name="mostBars"/> bars or fewer, or a tail
    /// of a single bar, stays whole.</summary>
    public Pareto FoldTail(double keptShare, int mostBars, Func<int, string> restName, string restColor)
    {
        if (Bars.Count <= mostBars)
            return this;

        int reachesKeptShare = Bars.TakeWhile(bar => bar.CumulativeShare < keptShare).Count() + 1;
        int kept = Math.Min(reachesKeptShare, Math.Max(mostBars, MajorityCount));
        int folded = Bars.Count - kept;
        if (folded < 2)
            return this;

        var rest = new ParetoBar(restName(folded), Bars.Skip(kept).Sum(bar => bar.Value), restColor, 100, IsRest: true);
        return this with { Bars = [.. Bars.Take(kept), rest] };
    }
}
