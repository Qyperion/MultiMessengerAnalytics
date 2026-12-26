using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record ReactionsByTypeRow
{
    public required string Name { get; init; }

    /// <summary>The folded types' names; null on a single type's row.</summary>
    public string? Hint { get; init; }

    public int MessagesCount { get; init; }
    public double MessagesWithReactionsPercentage { get; init; }
    public int TotalReactions { get; init; }
    /// <summary>Null without a reacted message.</summary>
    public double? AverageReactionsPerMessage { get; init; }
    public ReactionCount? TopReaction { get; init; }
}

public static class ReactionsByTypeRows
{
    private const int MinTypesToFold = 2;

    public static IReadOnlyList<ReactionsByTypeRow> Build(IReadOnlyList<ReactionsByMessageType> types)
    {
        if (types.All(type => type.TotalReactions == 0))
            return [];

        var reacted = types.Where(type => type.TotalReactions > 0).Select(RowOf);
        var unreacted = types.Where(type => type.TotalReactions == 0).ToList();
        IEnumerable<ReactionsByTypeRow> closing = unreacted.Count >= MinTypesToFold ? [Folded(unreacted)] : unreacted.Select(RowOf);

        return [.. reacted, .. closing];
    }

    private static ReactionsByTypeRow RowOf(ReactionsByMessageType type) => new()
    {
        Name = MediaTypeLabels.Singular(type.MessageType),
        MessagesCount = type.MessagesCount,
        MessagesWithReactionsPercentage = type.MessagesWithReactionsPercentage,
        TotalReactions = type.TotalReactions,
        AverageReactionsPerMessage = type.TotalReactions > 0 ? type.AverageReactionsPerMessage : null,
        TopReaction = type.TopReactions.Count > 0 ? type.TopReactions[0] : null,
    };

    private static ReactionsByTypeRow Folded(IReadOnlyList<ReactionsByMessageType> types) => new()
    {
        Name = $"Other types ({types.Count})",
        Hint = string.Join(", ", types
            .OrderByDescending(type => type.MessagesCount)
            .Select(type => MediaTypeLabels.Singular(type.MessageType))),
        MessagesCount = types.Sum(type => type.MessagesCount),
    };
}
