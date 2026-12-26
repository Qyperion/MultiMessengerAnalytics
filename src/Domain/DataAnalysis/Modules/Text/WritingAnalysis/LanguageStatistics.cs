using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using Panlingo.LanguageIdentification.CLD3;

using System.Globalization;
using System.Text;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;

/// <summary>Messages are joined into chunks short enough for CLD3 to read whole, so a mixed-in language keeps its own
/// share; a longer message is a chunk of its own, read in snippets.</summary>
public sealed class LanguageStatistics
{
    // CLD3 reads up to this many UTF-8 bytes whole; a longer text only through sampled snippets.
    private const int MaxChunkBytes = 512;

    // CLD3 leaves a shorter script span unjudged, so a lone word in another script ("pdf", "zoom") adds no language.
    private const int MinSpanBytes = 16;

    private const int MaxLanguagesPerChunk = 3;

    private static readonly Lazy<CLD3Detector> Cld3DetectorLazy = new(
        () => new CLD3Detector(minNumBytes: MinSpanBytes, maxNumBytes: MaxChunkBytes),
        LazyThreadSafetyMode.ExecutionAndPublication);

    private static CLD3Detector Cld3Detector => Cld3DetectorLazy.Value;

    public IReadOnlyList<DetectedLang> DetectedLanguages { get; }

    public static LanguageStatistics Empty { get; } = new(Array.Empty<Message>());

    public LanguageStatistics(IEnumerable<Message> messages)
        // WithText() keeps only messages with non-null, non-whitespace Text.
        : this(messages.WithText().Select(message => LinkParser.ParseLinks(message.Text!).TextWithoutLinks))
    {
    }

    private LanguageStatistics(IEnumerable<string> textsWithoutLinks) =>
        DetectedLanguages = DetectLanguages(textsWithoutLinks);

    internal static LanguageStatistics FromTextFacts(IReadOnlyList<MessageFacts> textFacts) =>
        new(textFacts.Select(fact => fact.TextLinks.TextWithoutLinks));

    private static List<DetectedLang> DetectLanguages(IEnumerable<string> texts)
    {
        var weights = new Dictionary<string, double>(StringComparer.Ordinal);
        var chunk = new StringBuilder();
        int chunkBytes = 0;

        foreach (var text in texts)
        {
            if (string.IsNullOrWhiteSpace(text))
                continue;

            int bytes = Encoding.UTF8.GetByteCount(text) + 1;
            if (chunkBytes + bytes > MaxChunkBytes)
            {
                AddLanguages(chunk.ToString(), weights);
                chunk.Clear();
                chunkBytes = 0;
            }

            chunk.Append(text).Append(' ');
            chunkBytes += bytes;
        }

        AddLanguages(chunk.ToString(), weights);

        double totalWeight = weights.Values.Sum();
        if (totalWeight == 0)
            return [];

        return weights
            .Select(entry => new DetectedLang(entry.Key, entry.Value / totalWeight))
            .OrderByDescending(detected => detected.Fraction)
            .ToList();
    }

    private static void AddLanguages(string chunk, Dictionary<string, double> weights)
    {
        if (chunk.Length == 0)
            return;

        foreach (var prediction in Cld3Detector.PredictLanguages(chunk, MaxLanguagesPerChunk))
        {
            if (!prediction.IsReliable)
                continue;

            string name = NameOf(prediction.Language);
            weights[name] = weights.GetValueOrDefault(name) + chunk.Length * prediction.Proportion;
        }
    }

    /// <summary>A language .NET has no name for goes by its code, so two of them never share one row.</summary>
    internal static string NameOf(string code) => CultureInfo.GetCultureInfo(code).EnglishName;
}
