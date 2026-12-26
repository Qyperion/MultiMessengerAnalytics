using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Rank">From 1, the year's top word.</param>
public sealed record WordFlowPlace(int Rank, int Count);

/// <param name="Places">One per year of the flow, null for a year whose top the word is not in.</param>
/// <param name="Color">Null for a word in one year's top only: it has no path to tell apart.</param>
public sealed record WordFlowPath(string Word, IReadOnlyList<WordFlowPlace?> Places, string? Color);

/// <summary>Each year's top words by place, and every word's path through the years.</summary>
public sealed record WordFlow(IReadOnlyList<int> Years, IReadOnlyList<WordFlowPath> Paths, int Depth)
{
    public static WordFlow Empty { get; } = new([], [], 0);

    public bool HasWords => Paths.Count > 0;

    /// <param name="years">Each year's words, ranked.</param>
    /// <param name="palette">Handed out to the recurring words in the order they first appear, so two words that
    /// start next to each other never share a color.</param>
    public static WordFlow Of(IReadOnlyList<(int Year, IReadOnlyList<WordElement> Words)> years, IReadOnlyList<string> palette)
    {
        if (years.All(year => year.Words.Count == 0))
            return Empty;

        var places = new Dictionary<string, WordFlowPlace?[]>(StringComparer.Ordinal);
        var firstSeen = new List<string>();
        for (int yearIndex = 0; yearIndex < years.Count; yearIndex++)
        {
            var words = years[yearIndex].Words;
            for (int rank = 0; rank < words.Count; rank++)
            {
                if (!places.TryGetValue(words[rank].Word, out var path))
                {
                    path = new WordFlowPlace?[years.Count];
                    places[words[rank].Word] = path;
                    firstSeen.Add(words[rank].Word);
                }
                path[yearIndex] = new WordFlowPlace(rank + 1, words[rank].Count);
            }
        }

        int colorIndex = 0;
        var paths = firstSeen
            .Select(word =>
            {
                var path = places[word];
                var color = path.Count(place => place is not null) >= 2 ? palette[colorIndex++ % palette.Count] : null;
                return new WordFlowPath(word, path, color);
            })
            .ToList();

        return new WordFlow([.. years.Select(year => year.Year)], paths, years.Max(year => year.Words.Count));
    }
}
