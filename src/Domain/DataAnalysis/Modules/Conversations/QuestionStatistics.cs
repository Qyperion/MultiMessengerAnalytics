using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed class QuestionStatistics
{
    public int TotalTextMessages { get; private set; }
    public int QuestionsCount { get; private set; }

    /// <summary>Of the text messages; null without one.</summary>
    public double? QuestionsPercentage { get; private set; }

    public QuestionStatistics(MessagesCache cache)
    {
        ArgumentNullException.ThrowIfNull(cache);
        CalculateStats(cache.MessagesWithText);
    }

    private void CalculateStats(IReadOnlyList<Message> textMessages)
    {
        TotalTextMessages = textMessages.Count;
        if (TotalTextMessages == 0)
            return;

        QuestionsCount = textMessages.Count(m => MessageTextRules.IsQuestion(m.Text));
        QuestionsPercentage = PercentageShares.Of(QuestionsCount, TotalTextMessages);
    }
}
