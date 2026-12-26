namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

public static class BusiestBin
{
    /// <summary>A tie goes to the earliest bin.</summary>
    public static int Of(IReadOnlyList<int> counts)
    {
        int busiest = 0;
        for (int bin = 1; bin < counts.Count; bin++)
        {
            if (counts[bin] > counts[busiest])
                busiest = bin;
        }
        return busiest;
    }
}
