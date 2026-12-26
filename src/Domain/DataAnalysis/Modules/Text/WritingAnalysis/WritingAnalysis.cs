using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;

public sealed class WritingAnalysis
{
    public MessagesPattern MessagesPattern { get; }
    public LanguageStatistics LanguageStatistics { get; }

    public WritingAnalysis(MessagesCache cache)
    {
        if (cache.MessagesWithText.IsEmpty())
        {
            MessagesPattern = MessagesPattern.Empty;
            LanguageStatistics = LanguageStatistics.Empty;
            return;
        }

        MessagesPattern? messagesPattern = null;
        LanguageStatistics? languageStatistics = null;

        Parallel.Invoke(
            () => messagesPattern = MessagesPattern.FromTextFacts(cache.TextFacts),
            () => languageStatistics = LanguageStatistics.FromTextFacts(cache.TextFacts)
        );

        // Parallel.Invoke returns only after both actions have run, and each sets its local.
        MessagesPattern = messagesPattern!;
        LanguageStatistics = languageStatistics!;
    }
}
