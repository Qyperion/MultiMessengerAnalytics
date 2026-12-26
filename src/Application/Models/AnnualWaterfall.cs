namespace MultiMessengerAnalytics.Application.Models;

/// <param name="PreviousTotal">Null for the first year, whose bar rises from zero.</param>
/// <param name="TooltipLines">The year with its note first, then the lines the deltas table shows for it.</param>
public sealed record AnnualWaterfallStep(int Year, int Total, int? PreviousTotal, bool IsPartial, IReadOnlyList<string> TooltipLines)
{
    public bool IsFirst => PreviousTotal is null;

    public bool IsFall => PreviousTotal is { } previous && Total < previous;

    /// <summary>Where the bar starts: the lower of the two totals it joins.</summary>
    public int Base => PreviousTotal is { } previous ? Math.Min(previous, Total) : 0;

    public int Height => PreviousTotal is { } previous ? Math.Abs(Total - previous) : Total;
}

/// <summary>Each year's total reached from the year before's, so a year's bar is its change.</summary>
public sealed record AnnualWaterfall(IReadOnlyList<AnnualWaterfallStep> Steps)
{
    public static AnnualWaterfall Empty { get; } = new([]);

    /// <summary>Two years at least: one alone has no change to draw.</summary>
    public bool HasChanges => Steps.Count >= 2;
}
