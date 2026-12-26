using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class MessageMetricsBuilder
{
    public static List<MessageMetrics> Build(
        IReadOnlyList<MessageFacts> facts, StatisticsConfiguration configuration, bool[] monologueFlags)
    {
        var metrics = new List<MessageMetrics>(facts.Count);

        for (int i = 0; i < facts.Count; i++)
        {
            var fact = facts[i];
            var message = fact.Message;
            bool isText = fact.IsText;
            int textLength = fact.TextLength;

            metrics.Add(new MessageMetrics
            {
                Message = message,
                IsText = isText,
                TextLength = textLength,
                Words = fact.Words,
                EmojisWithoutLinks = fact.EmojisWithoutLinks,
                IsMicro = isText && configuration.IsMicro(textLength),
                IsLong = isText && configuration.IsLong(textLength),
                IsQuestion = isText && MessageTextRules.IsQuestion(message.Text),
                IsInMonologue = monologueFlags[i],
                ReactionsCount = fact.ReactionsCount,
                Category = MessageClassifier.Classify(fact, configuration),
            });
        }

        return metrics;
    }
}
