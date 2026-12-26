using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record SimilarityRow
{
    public required string UserAId { get; init; }
    public required string UserA { get; init; }
    public required string UserBId { get; init; }
    public required string UserB { get; init; }

    /// <summary>Each dimension's <c>RawValueA</c> is User A's.</summary>
    public required StyleSimilarity Similarity { get; init; }
}
