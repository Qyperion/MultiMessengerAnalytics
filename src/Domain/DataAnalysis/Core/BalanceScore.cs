namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

internal static class BalanceScore
{
    /// <summary>1 = an even split, 0 = one user takes all (or fewer than two users), whatever the user count.</summary>
    public static double FromSharePercentages(IEnumerable<double> sharePercentages, int userCount)
    {
        if (userCount < 2)
            return 0;

        double uniform = 1.0 / userCount;
        double deviation = sharePercentages.Sum(percent => Math.Abs(percent / 100.0 - uniform));
        double maxDeviation = 2.0 * (1.0 - uniform);
        return Math.Clamp(1.0 - deviation / maxDeviation, 0.0, 1.0);
    }
}
