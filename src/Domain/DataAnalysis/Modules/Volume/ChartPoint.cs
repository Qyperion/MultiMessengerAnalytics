namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

public record ChartPoint
{
    public required string X { get; init; }
    public decimal Y { get; init; }
}
