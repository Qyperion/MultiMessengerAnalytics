namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

internal static class RecencyClassifier
{
    /// <param name="daysQuiet">Statistics days since the last message; null when there was none.</param>
    public static RecencyClass Classify(int? daysQuiet) => daysQuiet switch
    {
        <= StatisticsConstants.Recency.ActiveWithinDays => RecencyClass.Active,
        <= StatisticsConstants.Recency.FadingWithinDays => RecencyClass.Fading,
        _ => RecencyClass.Dormant,
    };
}
