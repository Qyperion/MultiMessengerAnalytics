namespace MultiMessengerAnalytics.Application.Charting;

public readonly record struct WholeNumberValueAxis(int Min, int Max)
{
    public int TickAmount => Max - Min;
}
