namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

/// <summary>A stretch of the history between two changes, with the level each measure held through it.</summary>
public sealed record Era
{
    public required int Index { get; init; }

    public required int FirstPeriod { get; init; }
    public required int PeriodCount { get; init; }

    public required DateTime From { get; init; }

    /// <summary>Exclusive: the start of the week after the era's last one.</summary>
    public required DateTime To { get; init; }

    public required int Messages { get; init; }

    /// <summary>In the measure's own unit; null where the era holds too little to tell.</summary>
    public required IReadOnlyDictionary<EraDimension, double?> Levels { get; init; }

    /// <summary>The middle half of the weeks' messages.</summary>
    public required double TypicalMessagesLow { get; init; }
    public required double TypicalMessagesHigh { get; init; }

    /// <summary>Half the era's weeks held this many messages or fewer.</summary>
    public required double MedianMessages { get; init; }

    /// <summary>Against the era before, the clearest first; only the measures that moved far enough to name.</summary>
    public IReadOnlyList<EraShift> Shifts { get; init; } = [];

    public double? LevelOf(EraDimension dimension) => Levels.GetValueOrDefault(dimension);
}

/// <param name="Score">The move in units of the measure's week-to-week noise.</param>
public sealed record EraShift(EraDimension Dimension, double Before, double After, double Score);

/// <param name="Eras">Empty for a history of too few whole weeks, or without a message in any of them.</param>
public sealed record EraAnalysis(IReadOnlyList<EraPeriod> Periods, IReadOnlyList<Era> Eras)
{
    public bool HasEras => Eras.Count > 0;
}
