using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

public sealed record StoredChatSummary
{
    public required ChatSummary Summary { get; init; }
    public DateTime SummarizedAtUtc { get; init; }
}
