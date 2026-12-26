using MultiMessengerAnalytics.Domain.MessagesSearching.Models;

namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

/// <summary>When the first match lies beyond the collapsed lines, the cut text opens at a fragment before it.</summary>
public sealed record HitText(IReadOnlyList<TextSegment> Full, IReadOnlyList<TextSegment> Collapsed, bool IsCollapsible)
{
    private const string Ellipsis = "…";

    public static HitText Of(IReadOnlyList<TextSegment> segments)
    {
        if (segments.Sum(segment => segment.Text.Length) <= StatisticsDisplayConstants.Messages.CollapsedTextLength)
            return new HitText(segments, segments, IsCollapsible: false);

        return new HitText(segments, FragmentAtFirstMatch(segments) ?? segments, IsCollapsible: true);
    }

    private static IReadOnlyList<TextSegment>? FragmentAtFirstMatch(IReadOnlyList<TextSegment> segments)
    {
        int matchIndex = FirstMatchIndex(segments);
        if (matchIndex < 0)
            return null;

        string before = string.Concat(segments.Take(matchIndex).Select(segment => segment.Text));
        if (before.Length <= StatisticsDisplayConstants.Messages.CollapsedMatchReach)
            return null;

        return [new TextSegment { Text = LeadBefore(before) }, .. segments.Skip(matchIndex)];
    }

    private static int FirstMatchIndex(IReadOnlyList<TextSegment> segments)
    {
        for (int index = 0; index < segments.Count; index++)
            if (segments[index].IsHighlighted)
                return index;
        return -1;
    }

    // Starts at the first word among the last characters; a word longer than all of them is cut inside.
    private static string LeadBefore(string before)
    {
        int start = before.Length - StatisticsDisplayConstants.Messages.FragmentLeadLength;
        for (int index = start - 1; index < before.Length; index++)
            if (char.IsWhiteSpace(before[index]))
                return $"{Ellipsis} {before[(index + 1)..].TrimStart()}";

        return Ellipsis + before[start..];
    }
}
