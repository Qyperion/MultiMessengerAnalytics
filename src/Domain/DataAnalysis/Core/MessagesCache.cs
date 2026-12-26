using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Collections.Frozen;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

public sealed class MessagesCache
{
    private static readonly (IReadOnlyDictionary<string, int> Counts, int TotalWords) EmptyWordData =
        (FrozenDictionary<string, int>.Empty, 0);

    private readonly Lazy<(IReadOnlyDictionary<string, int> Counts, int TotalWords)> _wordData;
    private readonly Lazy<LengthHistograms> _lengths;

    public IReadOnlyCollection<Message> AllMessages { get; }

    public IReadOnlyList<Message> MessagesWithText { get; }

    public IReadOnlyList<MessageFacts> TextFacts { get; }

    public IReadOnlyDictionary<string, int> WordCounts => _wordData.Value.Counts;

    public int TotalWordsCount => _wordData.Value.TotalWords;

    public LengthHistograms Lengths => _lengths.Value;

    public MessagesCache(IReadOnlyCollection<Message> messages)
        : this(messages, BuildTextFacts(messages))
    {
    }

    internal MessagesCache(UserScope scope)
        : this(scope.AllMessages, scope.TextFacts, () => scope.Lengths)
    {
    }

    internal static MessagesCache FromTextFacts(IReadOnlyList<MessageFacts> textFacts) =>
        new(textFacts.Select(fact => fact.Message).ToList(), textFacts);

    private MessagesCache(
        IReadOnlyCollection<Message> allMessages, IReadOnlyList<MessageFacts> textFacts, Func<LengthHistograms>? lengths = null)
    {
        AllMessages = allMessages;
        TextFacts = textFacts;
        MessagesWithText = textFacts.Select(fact => fact.Message).ToList();

        _wordData = new Lazy<(IReadOnlyDictionary<string, int>, int)>(() => BuildWordData(textFacts));
        _lengths = new Lazy<LengthHistograms>(lengths ?? (() => LengthHistograms.Of(textFacts)));
    }

    private static IReadOnlyList<MessageFacts> BuildTextFacts(IReadOnlyCollection<Message> messages) =>
        MessageFactsBuilder.BuildAll(messages).Where(fact => fact.IsText).ToList();

    private static (IReadOnlyDictionary<string, int> Counts, int TotalWords) BuildWordData(IReadOnlyList<MessageFacts> textFacts)
    {
        if (textFacts.Count == 0)
            return EmptyWordData;

        var wordCounts = new Dictionary<string, int>();
        int totalWords = 0;

        foreach (var fact in textFacts)
        {
            foreach (var word in fact.Words)
            {
                wordCounts.Increment(word);
                totalWords++;
            }
        }

        return (wordCounts, totalWords);
    }
}
