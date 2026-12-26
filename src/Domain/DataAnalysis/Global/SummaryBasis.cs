namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>What a summary depends on besides the messages; one built under another basis must be recomputed.</summary>
/// <param name="ZonesKey">Names every zone the messages are shown in; a single zone's id when there is only one.</param>
public readonly record struct SummaryBasis(string SettingsHash, string ZonesKey)
{
    public static SummaryBasis Of(StatisticsConfiguration configuration, string zonesKey) =>
        new(StatisticsSettingsHash.Compute(configuration), zonesKey);
}
