using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

/// <summary>A null counter means "not reported", never zero.</summary>
public sealed record PostProjection
{
    public required string PostId { get; init; }
    public required DateTime Date { get; init; }
    public required string TextPreview { get; init; }
    public required MessageCompositionCategory Category { get; init; }
    public int? Views { get; init; }
    public int? ForwardsCount { get; init; }
    public int ReactionsCount { get; init; }
    public int? CommentsCount { get; init; }

    /// <summary><c>forwards ÷ views</c>; null unless views clear the rate-metric floor.</summary>
    public double? Virality { get; init; }
}
