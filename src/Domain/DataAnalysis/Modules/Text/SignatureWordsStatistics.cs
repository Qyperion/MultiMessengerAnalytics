using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Text;
using System.Text.RegularExpressions;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.SignatureWords;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

/// <param name="Score">The z-score of Monroe, Colaresi and Quinn's "Fightin' Words": how far above the rest of the
/// chat the member uses the word, weighed by how much both sides wrote.</param>
public sealed record SignatureWord(string Word, int Count, double Score);

public sealed record Catchphrase(string Phrase, int Count);

public sealed record MemberSignature(IReadOnlyList<SignatureWord> Words, IReadOnlyList<Catchphrase> Catchphrases);

/// <summary>Per participant: the words that set them apart from the rest of the chat, and the whole messages they repeat
/// word for word.</summary>
public sealed partial class SignatureWordsStatistics
{
    private const int MaxRepeatedLetters = 2;

    // Closing punctuation and bracket smileys, however many and with spaces between them.
    private static readonly char[] PhraseEnding = ['.', ',', '!', '?', '…', ';', ':', '(', ')', ' '];

    private static readonly MemberSignature Empty = new([], []);

    private readonly Dictionary<string, MemberSignature> _byMember = new(StringComparer.Ordinal);

    public MemberSignature Of(string userId) => _byMember.GetValueOrDefault(userId, Empty);

    internal SignatureWordsStatistics(IReadOnlyList<UserScope> userScopes, CommonWords commonWords)
    {
        var participants = new List<(User User, UserScope Scope)>();
        foreach (var scope in userScopes)
        {
            if (scope.User is { } user)
                participants.Add((user, scope));
        }

        var wordCountsByMember = participants.Select(participant => new MessagesCache(participant.Scope).WordCounts).ToList();
        var chatCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var counts in wordCountsByMember)
        {
            foreach (var (word, count) in counts)
                chatCounts.Increment(word, count);
        }
        long chatTotal = chatCounts.Values.Sum(count => (long)count);

        var nameParts = NamePartsOf(participants.Select(participant => participant.User));
        AddMentionedHandleParts(nameParts, participants.SelectMany(participant => participant.Scope.TextFacts));

        for (var index = 0; index < participants.Count; index++)
        {
            var words = participants.Count >= 2
                ? SignatureWordsOf(wordCountsByMember[index], chatCounts, chatTotal, commonWords, nameParts)
                : [];
            var (user, scope) = participants[index];
            _byMember[user.Id] = new MemberSignature(words, CatchphrasesOf(scope));
        }
    }

    /// <summary>Split as the words are, so the handle "aleks_chernii" leaves out "aleks" and "chernii".</summary>
    private static HashSet<string> NamePartsOf(IEnumerable<User> users)
    {
        var parts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var user in users)
        {
            parts.UnionWith(user.FirstName.GetWords());
            parts.UnionWith(user.LastName.GetWords());
            parts.UnionWith((user.Username ?? string.Empty).GetWords());
        }
        return parts;
    }

    /// <summary>Taken from the whole chat, so a handle stays out also where someone writes it without the "@".</summary>
    private static void AddMentionedHandleParts(HashSet<string> parts, IEnumerable<MessageFacts> facts)
    {
        foreach (var fact in facts)
        {
            if (fact.Message.Text is not { } text || !text.Contains('@'))
                continue;

            foreach (var entity in fact.Message.Entities)
            {
                if (entity.Type == TextEntityType.Mention && entity.SliceOf(text) is { } mention)
                    parts.UnionWith(mention.GetWords());
            }

            foreach (var handle in MentionParser.Parse(text))
                parts.UnionWith(handle.GetWords());
        }
    }

    private static List<SignatureWord> SignatureWordsOf(
        IReadOnlyDictionary<string, int> memberCounts, Dictionary<string, int> chatCounts, long chatTotal,
        CommonWords commonWords, HashSet<string> nameParts)
    {
        long memberTotal = memberCounts.Values.Sum(count => (long)count);
        long restTotal = chatTotal - memberTotal;
        if (memberTotal == 0 || restTotal == 0)
            return [];

        var scored = new List<SignatureWord>();
        foreach (var (word, count) in memberCounts)
        {
            if (count < MinWordUses || word.Length < MinWordLength || commonWords.IsHidden(word) || nameParts.Contains(word))
                continue;

            int chatCount = chatCounts[word];
            int restCount = chatCount - count;
            double prior = PriorStrength * chatCount / chatTotal;

            double delta = LogOdds(count, memberTotal, prior) - LogOdds(restCount, restTotal, prior);
            double variance = 1 / (count + prior) + 1 / (restCount + prior);
            double score = delta / Math.Sqrt(variance);

            if (score > MinScore)
                scored.Add(new SignatureWord(word, count, score));
        }

        return scored
            .OrderByDescending(word => word.Score)
            .ThenBy(word => word.Word, StringComparer.Ordinal)
            .Take(TopWordsCount)
            .ToList();
    }

    private static double LogOdds(long count, long total, double prior) =>
        Math.Log((count + prior) / (total + PriorStrength - count - prior));

    /// <summary>"ну да", "Ну да!" and "ну да)))" are one phrase, shown in its most used spelling. The words are counted in
    /// the link-stripped text, so a message that is only a link has too few of them.</summary>
    private static List<Catchphrase> CatchphrasesOf(UserScope scope)
    {
        var spellingCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var fact in scope.TextFacts)
        {
            if (SpacedWordsCount(fact.TextLinks.TextWithoutLinks) < MinPhraseWords || fact.Message.Text is not { } text
                || !string.IsNullOrEmpty(fact.Message.ViaBotId) || EmailAddressRegex().IsMatch(text.Trim()))
                continue;

            spellingCounts.Increment(Normalize(text));
        }

        return spellingCounts
            .GroupBy(spelling => spelling.Key.TrimEnd(PhraseEnding), StringComparer.Ordinal)
            .Select(phrase => new Catchphrase(WordRanking.Rank(phrase).First().Key, phrase.Sum(spelling => spelling.Value)))
            .Where(phrase => phrase.Count >= MinPhraseRepeats)
            .OrderByDescending(phrase => phrase.Count)
            .ThenBy(phrase => phrase.Phrase, StringComparer.Ordinal)
            .Take(TopPhrasesCount)
            .ToList();
    }

    // The words of the rankings part at any mark, not only at spaces, which makes two of the smiley "о_о".
    private static int SpacedWordsCount(string text) => text
        .Split(default(char[]), StringSplitOptions.RemoveEmptyEntries)
        .Count(part => part.EnumerateRunes().Any(Rune.IsLetterOrDigit));

    // Bounded by the longest address there can be: unbounded, a long text of dots takes the square of its length.
    [GeneratedRegex(@"^[^\s@]{1,64}@[^\s@]{1,255}\.[^\s@]{1,63}$")]
    private static partial Regex EmailAddressRegex();

    private static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        char previous = '\0';
        int run = 0;
        foreach (char raw in text.Trim().ToLowerInvariant())
        {
            char next = char.IsWhiteSpace(raw) ? ' ' : raw;
            run = next == previous ? run + 1 : 1;
            previous = next;

            // Only letters are stretched: "1000" is another number than "100".
            if (next == ' ' ? run > 1 : char.IsLetter(next) && run > MaxRepeatedLetters)
                continue;
            builder.Append(next);
        }
        return builder.ToString();
    }
}
