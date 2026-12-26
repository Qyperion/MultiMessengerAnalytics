using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

/// <summary>Log scale, so "twice as long" weighs the same for short and long writers; each gap is measured in the
/// dimension's typical spread between people.</summary>
public sealed class StyleSimilarity
{
    private StyleSimilarity(IReadOnlyList<StyleDimensionScore> dimensionScores)
    {
        DimensionScores = dimensionScores;
        Score = dimensionScores.Average(dimension => dimension.Score);
        CloseDimensionsCount = dimensionScores.Count(dimension => dimension.IsClose);
    }

    /// <summary>0..1.</summary>
    public double Score { get; }

    public IReadOnlyList<StyleDimensionScore> DimensionScores { get; }

    public int CloseDimensionsCount { get; }

    public static StyleSimilarity? Between(UserMessagesStatistics a, UserMessagesStatistics b) =>
        HasEnoughText(a) && HasEnoughText(b) ? Between(a.StylometricFingerprint, b.StylometricFingerprint) : null;

    /// <summary>Over the dimensions both sides have a value for. Skips the message floor: compare participants through
    /// the other overload.</summary>
    public static StyleSimilarity? Between(StylometricFingerprint a, StylometricFingerprint b)
    {
        var dimensionsA = a.Dimensions;
        var dimensionsB = b.Dimensions;
        if (dimensionsA.Count != dimensionsB.Count)
            return null;

        List<StyleDimensionScore> scores = [];
        foreach (var (dimensionA, dimensionB) in dimensionsA.Zip(dimensionsB))
            if (dimensionA.RawValue is { } rawA && dimensionB.RawValue is { } rawB)
                scores.Add(ScoreDimension(dimensionA, rawA, rawB));

        return scores.Count > 0 ? new StyleSimilarity(scores) : null;
    }

    public static bool HasEnoughText(UserMessagesStatistics participant) =>
        participant.CountStatistics.TextMessagesCount >= StatisticsConstants.Stylometry.MinTextMessagesPerSide;

    private static StyleDimensionScore ScoreDimension(StylometricDimension dimension, double rawA, double rawB)
    {
        double logGap = Math.Abs(LogOf(rawA, dimension.LogOffset) - LogOf(rawB, dimension.LogOffset));
        double score = Math.Max(0, 1 - logGap / dimension.TypicalLogSpread / StatisticsConstants.Stylometry.SpreadsToZeroScore);
        return new StyleDimensionScore(dimension.Dimension, dimension.DisplayLabel, rawA, rawB, score);
    }

    // A negative or non-finite value reads as zero instead of turning the score into NaN.
    private static double LogOf(double raw, double offset) =>
        Math.Log((double.IsFinite(raw) && raw > 0 ? raw : 0) + offset);
}
