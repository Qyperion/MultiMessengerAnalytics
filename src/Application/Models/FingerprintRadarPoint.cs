using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record FingerprintRadarPoint
{
    private static readonly HashSet<StyleDimension> LengthDimensions =
    [
        StyleDimension.MeanMessageLength,
        StyleDimension.MeanSentenceLength,
    ];

    public required StyleDimension Dimension { get; init; }
    public required string DimensionLabel { get; init; }
    public IReadOnlyDictionary<string, double> ValueByUser { get; init; } = new Dictionary<string, double>();

    /// <summary>A member the dimension has no value for is left out.</summary>
    public IReadOnlyDictionary<string, double> RawValueByUser { get; init; } = new Dictionary<string, double>();

    public double? GetRaw(string userName) =>
        RawValueByUser.TryGetValue(userName, out var v) ? v : null;

    public double HighestRawValue => RawValueByUser.Values.DefaultIfEmpty(0).Max();

    public string? Unit => LengthDimensions.Contains(Dimension) ? "chars" : null;

    public string? Hint => Dimension == StyleDimension.MeanMessageLength ? MetricHelp.Hint(MetricKey.AverageMessageLength) : null;

    /// <summary>Percent dimensions are 0..100. Lengths get two decimals: three ("118,063") read as thousands.</summary>
    public string FormatRaw(double? raw) =>
        raw is not { } value ? Placeholder.Missing
        : Dimension.IsPercent ? NumberFormat.PercentValue(value)
        : LengthDimensions.Contains(Dimension) ? NumberFormat.Decimal2(value)
        : NumberFormat.Decimal3(value);
}
