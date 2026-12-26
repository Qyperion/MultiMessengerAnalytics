namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

/// <summary>A reading of the burstiness within a day: below <see cref="StatisticsConstants.Rhythm.EvenBelow"/>, up to
/// <see cref="StatisticsConstants.Rhythm.SharpAbove"/>, above it.</summary>
public enum RhythmBand
{
    FairlyEven,
    Bursts,
    SharpBursts,
}
