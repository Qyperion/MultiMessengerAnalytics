using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

using System.Reflection;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

public static class StyleFingerprints
{
    /// <param name="rawValues">One per dimension, in fingerprint order.</param>
    public static StylometricFingerprint With(double?[] rawValues)
    {
        var cache = new MessagesCache([new Message { MessageId = "1", Text = "Hello world.", Date = new DateTime(2024, 1, 1) }]);
        var fingerprint = new StylometricFingerprint(
            new CountStatistics(cache, new StatisticsConfiguration()), MessagesPattern.FromTextFacts(cache.TextFacts), new WordsStatistics(cache));

        // The public constructor derives raw values from messages; measured values are set on the production
        // dimensions so each keeps its real comparison scale.
        var dimensions = fingerprint.Dimensions.Zip(rawValues, (dimension, raw) => dimension with { RawValue = raw }).ToList();
        typeof(StylometricFingerprint)
            .GetField("<Dimensions>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(fingerprint, dimensions);
        return fingerprint;
    }

    /// <summary>Every dimension of <paramref name="baseline"/> moved up by <paramref name="spreads"/> of its own typical
    /// spread on its log scale.</summary>
    public static StylometricFingerprint ShiftedBy(StylometricFingerprint baseline, double spreads) =>
        With([.. baseline.Dimensions.Select(dimension => (double?)Shifted(dimension, spreads))]);

    private static double Shifted(StylometricDimension dimension, double spreads) =>
        Math.Exp(Math.Log((dimension.RawValue ?? 0) + dimension.LogOffset) + spreads * dimension.TypicalLogSpread)
        - dimension.LogOffset;
}
