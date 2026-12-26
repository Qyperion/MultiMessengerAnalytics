using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Collections.Concurrent;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

internal static class MessageFactsBuilder
{
    public static IReadOnlyList<MessageFacts> BuildAll(IReadOnlyCollection<Message> messages) =>
        BuildAll(messages, AnalysisParallelism.For(CancellationToken.None));

    /// <summary>Preserves the order of <paramref name="messages"/>.</summary>
    /// <param name="entitiesAreComplete"><see cref="MessageFacts.EntitiesAreComplete"/> of every fact.</param>
    public static IReadOnlyList<MessageFacts> BuildAll(
        IReadOnlyCollection<Message> messages, ParallelOptions parallelOptions, bool entitiesAreComplete = true)
    {
        var source = messages as IReadOnlyList<Message> ?? messages.ToList();
        var internPool = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        var facts = new MessageFacts[source.Count];

        Parallel.For(0, source.Count, parallelOptions, index => facts[index] = CreateFact(source[index], internPool, entitiesAreComplete));

        return facts;
    }

    public static MessageFacts CreateFact(
        Message message, ConcurrentDictionary<string, string> internPool, bool entitiesAreComplete = true)
    {
        if (!message.IsTextMessage)
        {
            return new MessageFacts
            {
                Message = message,
                IsText = false,
                TextLength = 0,
                Words = [],
                Emojis = [],
                EmojisWithoutLinks = [],
                LinkParseResult = null,
                ReactionsCount = message.ReactionsCount,
                EntitiesAreComplete = entitiesAreComplete,
            };
        }

        var text = message.Text;
        var linkParseResult = LinkParser.ParseLinks(text);
        var emojis = Intern(text.GetEmojis(), internPool);
        return new MessageFacts
        {
            Message = message,
            IsText = true,
            TextLength = text.Length,
            Words = Intern(linkParseResult.TextWithoutLinks.GetWords(), internPool),
            Emojis = emojis,
            EmojisWithoutLinks = string.Equals(linkParseResult.TextWithoutLinks, text, StringComparison.Ordinal)
                ? emojis
                : Intern(linkParseResult.TextWithoutLinks.GetEmojis(), internPool),
            LinkParseResult = linkParseResult,
            ReactionsCount = message.ReactionsCount,
            EntitiesAreComplete = entitiesAreComplete,
        };
    }

    private static string[] Intern(IEnumerable<string> tokens, ConcurrentDictionary<string, string> internPool)
    {
        List<string>? result = null;
        foreach (var token in tokens)
            (result ??= []).Add(internPool.GetOrAdd(token, token));

        return result is null ? [] : [.. result];
    }
}
