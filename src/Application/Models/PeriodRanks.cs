namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Rank">From 1, the busiest of the shown in the period.</param>
public sealed record PeriodRankPlace(int Rank, int Messages);

/// <param name="Places">One per period, null where nothing was written or the period has no places.</param>
public sealed record PeriodRankLine(string Name, string Color, IReadOnlyList<PeriodRankPlace?> Places)
{
    /// <param name="last">Inclusive.</param>
    public bool HasPlaceIn(int first, int last) => Places.Skip(first).Take(last - first + 1).Any(place => place is not null);
}

/// <summary>The places by messages of a group's shown members, or of the chats shown, period by period. A period with
/// too few messages in all has no places: a handful of messages would order them at random.</summary>
/// <param name="QuietRuns">Inclusive index ranges of <paramref name="Periods"/> without places.</param>
public sealed record PeriodRanks(
    IReadOnlyList<string> Periods, IReadOnlyList<PeriodRankLine> Lines, IReadOnlyList<(int Start, int End)> QuietRuns)
{
    public static PeriodRanks Empty { get; } = new([], [], []);

    public bool HasPlaces => Lines.Count > 0;

    public int Depth => Lines.Count;

    public bool NeedsWindow => Periods.Count > StatisticsDisplayConstants.Trends.RankedPeriodsWindow;

    /// <summary>The axis runs from the first period with places to the last one. Equal counts keep the order of
    /// <paramref name="ranked"/>, which is their order over the whole history.</summary>
    /// <param name="totalMessages">Everyone's messages per period, the tail outside <paramref name="ranked"/>
    /// included.</param>
    public static PeriodRanks Of(
        IReadOnlyList<string> periods,
        IReadOnlyList<decimal> totalMessages,
        IReadOnlyList<PeriodMessages> ranked,
        int minTotalMessages)
    {
        bool HasPlacesAt(int period) =>
            totalMessages[period] >= minTotalMessages && ranked.Any(line => line.Messages[period] > 0);

        var placed = Enumerable.Range(0, periods.Count).Where(HasPlacesAt).ToList();
        if (placed.Count == 0)
            return Empty;

        int first = placed[0];
        int length = placed[^1] - first + 1;
        var places = ranked.Select(_ => new PeriodRankPlace?[length]).ToList();
        foreach (int period in placed)
        {
            var order = Enumerable.Range(0, ranked.Count)
                .Where(line => ranked[line].Messages[period] > 0)
                .OrderByDescending(line => ranked[line].Messages[period])
                .ToList();
            for (int rank = 0; rank < order.Count; rank++)
                places[order[rank]][period - first] = new PeriodRankPlace(rank + 1, (int)ranked[order[rank]].Messages[period]);
        }

        var lines = ranked
            .Select((source, index) => new PeriodRankLine(source.Name, source.Color, places[index]))
            .Where(line => line.Places.Any(place => place is not null))
            .ToList();

        return new PeriodRanks([.. periods.Skip(first).Take(length)], lines, QuietRunsOf(placed, first));
    }

    private static List<(int Start, int End)> QuietRunsOf(List<int> placed, int first)
    {
        var runs = new List<(int Start, int End)>();
        for (int i = 1; i < placed.Count; i++)
            if (placed[i] - placed[i - 1] > 1)
                runs.Add((placed[i - 1] + 1 - first, placed[i] - 1 - first));
        return runs;
    }
}
