namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

/// <param name="Score">0..1, 1 for equal values.</param>
public sealed record StyleDimensionScore(StyleDimension Dimension, string DisplayLabel, double RawValueA, double RawValueB, double Score)
{
    public bool IsClose => Score >= StatisticsConstants.Stylometry.CloseDimensionScore;
}
