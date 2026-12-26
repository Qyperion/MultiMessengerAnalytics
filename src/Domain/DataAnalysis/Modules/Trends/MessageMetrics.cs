using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal sealed class MessageMetrics
{
    public required Message Message { get; init; }
    public required bool IsText { get; init; }
    public required int TextLength { get; init; }
    public required string[] Words { get; init; }
    public required string[] EmojisWithoutLinks { get; init; }
    public required bool IsMicro { get; init; }
    public required bool IsLong { get; init; }
    public required bool IsQuestion { get; init; }
    public required bool IsInMonologue { get; init; }
    public required long ReactionsCount { get; init; }
    public required MessageCompositionCategory Category { get; init; }

    public bool HasReactions => ReactionsCount > 0;
}
