using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models.Global;

public static class ComparedChatsSelection
{
    private const char QuerySeparator = ',';

    /// <summary>Null for an absent or empty value: the default pair.</summary>
    public static IReadOnlyList<string>? ParseQueryValue(string? value) =>
        value?.Split(QuerySeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray() is { Length: > 0 } keys
            ? keys
            : null;

    public static string ToQueryValue(IEnumerable<string> keys) => string.Join(QuerySeparator, keys);

    /// <summary>Drops keys of chats gone after a Refresh or from the other scope.</summary>
    public static IReadOnlyList<string>? Resolve(GlobalAnalysisResult result, IReadOnlyList<string>? keys, string? highlightedChatKey)
    {
        if (result.ChatRows.Count < ComparedChats.MinCount)
            return null;

        var busiestFirst = result.ChatRows.Select(GlobalPresentationContext.ChatKey).ToList();
        var known = busiestFirst.ToHashSet(StringComparer.Ordinal);

        var chosen = (keys ?? [])
            .Where(known.Contains)
            .Distinct(StringComparer.Ordinal)
            .Take(ComparedChats.MaxCount)
            .ToList();

        if (chosen.Count == 0)
            chosen.Add(highlightedChatKey is not null && known.Contains(highlightedChatKey) ? highlightedChatKey : busiestFirst[0]);
        if (chosen.Count < ComparedChats.MinCount)
            chosen.Add(busiestFirst.First(key => !chosen.Contains(key)));
        return chosen;
    }

    public static IReadOnlyList<string>? WithNextChat(GlobalAnalysisResult result, IReadOnlyList<string> keys)
    {
        if (keys.Count >= ComparedChats.MaxCount)
            return null;

        return result.ChatRows.Select(GlobalPresentationContext.ChatKey).FirstOrDefault(key => !keys.Contains(key)) is { } next
            ? [.. keys, next]
            : null;
    }

    public static IReadOnlyList<string>? Without(IReadOnlyList<string> keys, int index) =>
        keys.Count > ComparedChats.MinCount && index >= 0 && index < keys.Count
            ? [.. keys.Where((_, position) => position != index)]
            : null;
}
