using System.Collections.Frozen;
using System.Globalization;
using System.Reflection;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

/// <summary>A chat applies only its own languages' lists (<see cref="ForWords"/>), so a German "die" stays a word in an
/// English chat. Word counts never consult them.</summary>
public sealed class CommonWords
{
    private const string ResourcePrefix = "CommonWords.";
    private const string ResourceExtension = ".txt";
    private const char CommentMarker = '#';

    private static readonly FrozenDictionary<string, FrozenSet<string>> WordsByLanguage = Load();

    private static readonly FrozenSet<string> ListedWords = WordsByLanguage.Values
        .SelectMany(list => list)
        .ToFrozenSet(StringComparer.Ordinal);

    private readonly FrozenSet<string>[] _lists;

    private CommonWords(IEnumerable<string> languages)
    {
        Languages = languages.Order(StringComparer.Ordinal).ToList();
        _lists = Languages.Select(language => WordsByLanguage[language]).ToArray();
    }

    /// <summary>What a ranking is cut by before the chat's languages are known.</summary>
    public static CommonWords EveryLanguage { get; } = new(WordsByLanguage.Keys);

    /// <summary>English names; empty when no list covers the chat, which then hides only numbers.</summary>
    public IReadOnlyList<string> Languages { get; }

    /// <summary>Greedy: each next list counts only words no earlier pick holds, so what a related language shares
    /// ("в", "на" in Ukrainian and Russian) does not pass for it.</summary>
    /// <param name="wordCounts">May be just the top of the ranking, as long as every function word is in it.</param>
    /// <param name="wordsCount">All the chat's words: the whole the shares are taken of.</param>
    public static CommonWords ForWords(IEnumerable<WordElement> wordCounts, long wordsCount)
    {
        var picked = new List<string>();
        // A word no list holds covers nothing, so only listed words no pick holds yet are walked round after round.
        var uncovered = wordCounts.Where(word => Holds(ListedWords, word.Word)).ToList();

        while (true)
        {
            double minCovered = picked.Count == 0
                ? wordsCount * StatisticsConstants.Words.MinCommonWordsLanguageShare
                : Math.Max(
                    wordsCount * StatisticsConstants.Words.MinCommonWordsAddedLanguageShare,
                    StatisticsConstants.Words.MinCommonWordsAddedLanguageUses);

            var (language, covered) = WordsByLanguage
                .Where(entry => !picked.Contains(entry.Key))
                .Select(entry => (Language: entry.Key, Covered: CoveredBy(entry.Value, uncovered)))
                .OrderByDescending(candidate => candidate.Covered)
                .ThenBy(candidate => candidate.Language, StringComparer.Ordinal)
                .FirstOrDefault();

            if (language is null || covered == 0 || covered < minCovered)
                return new CommonWords(picked);

            picked.Add(language);
            uncovered = uncovered.Where(word => !Holds(WordsByLanguage[language], word.Word)).ToList();
        }
    }

    public bool Contains(string word)
    {
        foreach (var list in _lists)
        {
            if (Holds(list, word))
                return true;
        }
        return false;
    }

    /// <summary>Numbers (words without a letter) hide together with the common words.</summary>
    public bool IsHidden(string word) => Contains(word) || !word.Any(char.IsLetter);

    /// <summary>A word of the list, or an elided one of it run together with another ("c'est", "l'ho"). A list keeps its
    /// elided words with their apostrophe, so where the sign is a part of a word ("з'їм") it splits nothing.</summary>
    private static bool Holds(FrozenSet<string> list, string word)
    {
        if (list.Contains(word))
            return true;

        int rest = word.IndexOf('\'') + 1;
        return rest > 0 && list.Contains(word[..rest]) && list.Contains(word[rest..]);
    }

    private static long CoveredBy(FrozenSet<string> list, IEnumerable<WordElement> words) =>
        words.Where(word => Holds(list, word.Word)).Sum(word => (long)word.Count);

    private static FrozenDictionary<string, FrozenSet<string>> Load()
    {
        var assembly = typeof(CommonWords).Assembly;
        var lists = new Dictionary<string, FrozenSet<string>>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames().Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)))
        {
            string isoCode = resource[ResourcePrefix.Length..^ResourceExtension.Length];
            lists.Add(CultureInfo.GetCultureInfo(isoCode).EnglishName, Read(assembly, resource));
        }
        return lists.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static FrozenSet<string> Read(Assembly assembly, string resource)
    {
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Embedded word list {resource} is missing.");
        using var reader = new StreamReader(stream);
        var words = new HashSet<string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            var word = line.Trim();
            if (word.Length > 0 && word[0] != CommentMarker)
                words.Add(word);
        }
        return words.ToFrozenSet(StringComparer.Ordinal);
    }
}
