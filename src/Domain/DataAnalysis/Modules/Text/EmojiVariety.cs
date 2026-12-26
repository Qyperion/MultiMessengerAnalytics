using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

/// <summary>How varied the emoji of someone's text are; reactions are not counted.</summary>
/// <param name="EffectiveNumber">The exponent of the Shannon entropy of the uses: how many emoji there would be if each
/// were used equally often. Null below <see cref="StatisticsConstants.EmojiVariety.MinUses"/> uses, as is
/// <paramref name="TopShare"/>: on a handful of emoji both say more about chance than about the person.</param>
/// <param name="TopShare">0..1, of the <see cref="StatisticsConstants.EmojiVariety.TopShareCount"/> most used.</param>
public sealed record EmojiVariety(int Uses, int Distinct, double? EffectiveNumber, double? TopShare)
{
    internal static EmojiVariety Of(MessagesCache cache) => Of(WordRanking.CountEmojis(cache.TextFacts));

    public static EmojiVariety Of(IReadOnlyDictionary<string, int> counts)
    {
        int uses = counts.Values.Sum();
        if (uses < StatisticsConstants.EmojiVariety.MinUses)
            return new(uses, counts.Count, null, null);

        double entropy = 0;
        foreach (var count in counts.Values)
        {
            double share = (double)count / uses;
            entropy -= share * Math.Log(share);
        }

        int top = counts.Values
            .OrderByDescending(count => count)
            .Take(StatisticsConstants.EmojiVariety.TopShareCount)
            .Sum();

        return new(uses, counts.Count, Math.Exp(entropy), (double)top / uses);
    }
}
