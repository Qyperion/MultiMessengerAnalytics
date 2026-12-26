using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Charting;

public readonly record struct RoundValueAxis(double Max, int TickAmount, int Decimals)
{
    /// <summary>The top as a note names it, with the decimals the axis itself is written with.</summary>
    public string TopText => NumberFormat.UpToDecimals(Max, Decimals);
}
