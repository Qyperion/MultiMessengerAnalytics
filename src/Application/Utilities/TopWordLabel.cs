using MultiMessengerAnalytics.Domain.DataAnalysis;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>Names its length threshold, since word lists elsewhere count shorter words.</summary>
public static class TopWordLabel
{
    public static string Caption(long count) =>
        $"used {NumberFormat.Quantity(count, "time")} · words of ≥{StatisticsConstants.Words.DefaultMinWordLength} letters";
}
