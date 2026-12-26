using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public static class ExclusiveWords
{
    /// <summary>Words of one side no other side ever used — any word of theirs counts, not only their top words —
    /// most used first.</summary>
    public static IEnumerable<WordElement> Of(
        UserMessagesStatistics own, IEnumerable<UserMessagesStatistics> others, bool showCommonWords, CommonWords commonWords)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(others);
        ArgumentNullException.ThrowIfNull(commonWords);

        var otherSides = others.Select(other => other.WordsStatistics).ToList();

        return own.WordsStatistics.WordsCounts
            .WhereShown(showCommonWords, commonWords)
            .Where(word => word.Count >= StatisticsConstants.Words.ExclusiveWordsMinCount
                           && word.Word.Length >= StatisticsConstants.Words.DefaultMinWordLength
                           && !otherSides.Exists(other => other.Uses(word.Word)));
    }
}
