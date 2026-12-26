namespace MultiMessengerAnalytics.Application.Models;

/// <param name="IsRest">The tile that folds the tail together, drawn neutral.</param>
public sealed record TreemapTile(string Name, int Value, bool IsRest = false)
{
    /// <summary>Below this a treemap has nothing to compare, and the table beside it says it all.</summary>
    public const int MinTilesToDraw = 3;

    /// <param name="ranked">Largest first.</param>
    public static IReadOnlyList<TreemapTile> Top<TItem>(
        IReadOnlyList<TItem> ranked, int topCount, Func<TItem, string> name, Func<TItem, int> value) =>
        [.. ranked.Take(topCount).Select(item => new TreemapTile(name(item), value(item)))];

    /// <param name="ranked">Largest first.</param>
    public static IReadOnlyList<TreemapTile> TopWithRest<TItem>(
        IReadOnlyList<TItem> ranked, int topCount, Func<TItem, string> name, Func<TItem, int> value)
    {
        var (top, tail) = GroupPresentationContext.SplitTopK(ranked, topCount);
        List<TreemapTile> tiles = [.. top.Select(item => new TreemapTile(name(item), value(item)))];
        if (tail.Count > 0)
            tiles.Add(new TreemapTile(GroupPresentationContext.OthersLabel(tail.Count), tail.Sum(value), IsRest: true));
        return tiles;
    }
}
