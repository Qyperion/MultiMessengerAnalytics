using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

internal static class AnalysisInput
{
    public static string LastMessageIdOf(IReadOnlyCollection<Message> messages) =>
        (messages.Max(MessageOrder.Sent) ?? throw new InvalidOperationException("No messages")).MessageId;
}
