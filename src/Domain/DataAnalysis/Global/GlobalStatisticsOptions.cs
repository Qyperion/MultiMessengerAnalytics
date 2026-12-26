namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

public sealed record GlobalStatisticsOptions
{
    public int MinMessagesPerChat { get; init; } = StatisticsConstants.Global.DefaultMinMessagesPerChat;

    /// <summary>Only the Relationships leagues apply it; the merge never reads it, but it travels here so a change
    /// re-merges.</summary>
    public int MinMessagesPerLeague { get; init; } = StatisticsConstants.Global.DefaultMinMessagesPerLeague;

    /// <summary>A chat under the ranking floor stays out of the leagues too, whichever floor is higher.</summary>
    public int LeagueFloor => Math.Max(MinMessagesPerChat, MinMessagesPerLeague);
}
