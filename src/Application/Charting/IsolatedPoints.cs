namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>A point with a gap or the axis end on both sides: a line through it has no length, so a chart marks it with
/// a dot of the line's color.</summary>
public static class IsolatedPoints
{
    public static IReadOnlyList<int> IndexesOf<T>(IReadOnlyList<T?> values)
        where T : struct
    {
        var indexes = new List<int>();
        for (int index = 0; index < values.Count; index++)
        {
            bool hasPrevious = index > 0 && values[index - 1].HasValue;
            bool hasNext = index + 1 < values.Count && values[index + 1].HasValue;
            if (values[index].HasValue && !hasPrevious && !hasNext)
                indexes.Add(index);
        }

        return indexes;
    }
}
