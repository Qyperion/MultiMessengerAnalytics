namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public static class CommonWordsExtensions
{
    extension<T>(IEnumerable<T> ranked)
    {
        /// <summary>Cuts after the <paramref name="count"/>-th word no list holds, so the top <paramref name="count"/>
        /// survives either showing or hiding any chat's common words.</summary>
        public IReadOnlyList<T> TakeKeepingCommonWords(int count, Func<T, string> wordOf)
        {
            var kept = new List<T>();
            int shownCount = 0;
            foreach (var item in ranked)
            {
                if (shownCount == count)
                    break;
                kept.Add(item);
                if (!CommonWords.EveryLanguage.IsHidden(wordOf(item)))
                    shownCount++;
            }
            return kept;
        }

        public IEnumerable<T> WhereShown(bool showCommonWords, CommonWords commonWords, Func<T, string> wordOf) =>
            showCommonWords ? ranked : ranked.Where(item => !commonWords.IsHidden(wordOf(item)));
    }

    extension(IEnumerable<WordElement> ranked)
    {
        /// <inheritdoc cref="TakeKeepingCommonWords{T}(IEnumerable{T}, int, Func{T, string})"/>
        public IReadOnlyList<WordElement> TakeKeepingCommonWords(int count) => ranked.TakeKeepingCommonWords(count, word => word.Word);

        public IEnumerable<WordElement> WhereShown(bool showCommonWords, CommonWords commonWords) =>
            ranked.WhereShown(showCommonWords, commonWords, word => word.Word);
    }
}
