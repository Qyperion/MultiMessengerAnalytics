namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

/// <summary>Measured in statistics days to the corpus' last day, never the wall clock, for determinism.</summary>
public enum RecencyClass
{
    Active,
    Fading,
    Dormant,
}
