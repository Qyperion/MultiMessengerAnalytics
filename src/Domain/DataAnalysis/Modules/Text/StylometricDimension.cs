namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public sealed record StylometricDimension
{
    public required StyleDimension Dimension { get; init; }

    /// <summary>Null where the participant's text gives the dimension nothing to measure, or is too short for it.</summary>
    public double? RawValue { get; init; }

    public required string DisplayLabel { get; init; }

    /// <summary>Added before the log so zero stays comparable; in <see cref="RawValue"/> units.</summary>
    public required double LogOffset { get; init; }

    /// <summary>The typical gap between people, in natural-log units.</summary>
    public required double TypicalLogSpread { get; init; }
}
