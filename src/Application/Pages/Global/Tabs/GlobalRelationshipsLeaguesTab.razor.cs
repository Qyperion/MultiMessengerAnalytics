using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalRelationshipsLeaguesTabComponent : GlobalRelationshipsTabBase
{
    protected string InitiativeLeagueNote =>
        "Who tends to restart the conversation — my share of the first messages after at least " +
        $"{ThresholdFormat.Duration(Configuration.InitiativeGapThreshold)} of silence, against " +
        (IsGroup ? "the other members'." : "the partner's.");

    protected IReadOnlyList<ChatLeague> BalanceLeagues => View.BalanceLeagues;
    protected IReadOnlyList<ChatLeague> InitiativeLeagues => View.InitiativeLeagues;

    protected bool HasResponseData => View.HasResponseData;

    protected bool HasRhythmLeague => View.HasRhythmLeague;
    protected IReadOnlyList<RhythmLeagueRow> SteadiestChats => View.SteadiestChats;
    protected IReadOnlyList<RhythmLeagueRow> BurstiestChats => View.BurstiestChats;

    protected static string BurstinessHint => MetricHelp.Hint(MetricKey.Burstiness);

    protected string RhythmLeagueNote => string.Join(' ', new[]
    {
        "How evenly each chat spreads the messages of a day: near −1 an even rhythm, 0 random, near +1 runs of messages " +
        "with long quiet stretches between them.",
        $"Chats come in runs, so the labels read the scale for chats: under {NumberFormat.Decimal2(StatisticsConstants.Rhythm.EvenBelow)} " +
        $"fairly even, from {NumberFormat.Decimal2(StatisticsConstants.Rhythm.EvenBelow)} bursts, above " +
        $"{NumberFormat.Decimal2(StatisticsConstants.Rhythm.SharpAbove)} sharp bursts.",
        $"Chats under {NumberFormat.Quantity(View.RhythmLeagueFloor, "message")} or with fewer than " +
        $"{NumberFormat.Integer(StatisticsConstants.Rhythm.MinGaps)} pauses within a day are left out.",
        UnrankedChatsNote,
    }.OfType<string>());
    protected IReadOnlyList<ResponseLeagueEntry> IAnswerFastest => View.IAnswerFastest;
    protected IReadOnlyList<ResponseLeagueEntry> TheyAnswerFastest => View.TheyAnswerFastest;
}
