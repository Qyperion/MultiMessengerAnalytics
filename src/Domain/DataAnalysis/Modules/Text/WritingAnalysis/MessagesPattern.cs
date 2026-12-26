using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;

public sealed partial class MessagesPattern
{
    // The share of commas is taken of the texts joined into one, a space after each.
    private const int SpaceAfterEachText = 1;

    [GeneratedRegex(@"\.{2,}")]
    private static partial Regex MultiDotsRegex();

    [GeneratedRegex("[!?]{2,}")]
    private static partial Regex MultiExclamationOrQuestionRegex();

    public CharCaseInfo TotalCharsCaseInfo { get; private set; } = new(0, 0);
    public CharCaseInfo FirstMessagesCharsCaseInfo { get; private set; } = new(0, 0);
    public CharCaseInfo FirstSentencesCharsCaseInfo { get; private set; } = new(0, 0);
    public int SentencesCount { get; private set; }

    // 0..1 of the processed text length. This share, the mean and the percentages below are null with nothing to divide by.
    public double? CommasFraction { get; private set; }
    public double? MeanSentenceLength { get; private set; }

    /// <summary>The last visible grapheme of each message, emoji left out: those are counted in <see cref="EmojiEndingsCount"/>.</summary>
    public IReadOnlyList<(string Ending, int Count)> MessageEndings { get; private set; } = [];
    public int EmojiEndingsCount { get; private set; }
    public IReadOnlyList<(char Char, int Count)> PunctuationMarksList { get; private set; } = [];
    public PunctuationFingerprint Fingerprint { get; private set; } = new();

    public static MessagesPattern Empty { get; } = new([]);

    public int ShoutingMessagesCount { get; private set; }
    public double? ShoutingMessagesPercentage { get; private set; }
    public int StretchingMessagesCount { get; private set; }
    public double? StretchingMessagesPercentage { get; private set; }

    // Private so callers go through the named factories and can never feed text that still carries links.
    private MessagesPattern(IEnumerable<string> messagesWithoutLinks) =>
        CalculateStatsFromFiltered(messagesWithoutLinks);

    internal static MessagesPattern FromTextFacts(IReadOnlyList<MessageFacts> textFacts) =>
        new(textFacts.Select(fact => fact.TextLinks.TextWithoutLinks));

    private void CalculateStatsFromFiltered(IEnumerable<string> messagesWithoutLinks)
    {
        var clearedMessages = messagesWithoutLinks
            .Select(message => message.Trim())
            .Where(message => message.Length >= 1)
            .ToList();

        if (clearedMessages.IsEmpty())
            return;

        CalculateTotalCharsStats(clearedMessages);
        CalculateFirstMessagesCharsStats(clearedMessages);
        CalculateSentencesStats(clearedMessages);
        CalculateCharsStats(clearedMessages);
        CalculateFingerprint(clearedMessages);
        CalculateEmphasis(clearedMessages);
    }

    private void CalculateTotalCharsStats(List<string> messages)
    {
        int uppercaseTotalCharsCount = 0;
        int lowercaseTotalCharsCount = 0;

        foreach (var message in messages)
        {
            foreach (char ch in message)
            {
                if (char.IsUpper(ch))
                    uppercaseTotalCharsCount++;
                else if (char.IsLower(ch))
                    lowercaseTotalCharsCount++;
            }
        }

        TotalCharsCaseInfo = new CharCaseInfo(uppercaseTotalCharsCount, lowercaseTotalCharsCount);
    }

    private void CalculateFirstMessagesCharsStats(List<string> messages) =>
        FirstMessagesCharsCaseInfo = CaseOfFirstChars(messages);

    private void CalculateSentencesStats(List<string> messages)
    {
        List<string> sentences = GetSentencesFromMessages(messages);
        SentencesCount = sentences.Count;
        MeanSentenceLength = sentences.Count > 0 ? sentences.Average(sentence => sentence.Length) : null;

        FirstSentencesCharsCaseInfo = CaseOfFirstChars(sentences);
    }

    // Every text here is trimmed and non-empty.
    private static CharCaseInfo CaseOfFirstChars(List<string> texts)
    {
        int uppercase = 0;
        int lowercase = 0;
        foreach (var text in texts)
        {
            if (char.IsUpper(text[0]))
                uppercase++;
            else if (char.IsLower(text[0]))
                lowercase++;
        }

        return new CharCaseInfo(uppercase, lowercase);
    }

    private static List<string> GetSentencesFromMessages(List<string> messages)
    {
        var allSentences = new List<string>();
        foreach (var message in messages)
            allSentences.AddRange(SentenceSplitter.Split(message));

        return allSentences;
    }

    private void CalculateCharsStats(List<string> messages)
    {
        var endingCounts = new Dictionary<string, int>();
        int emojiEndings = 0;
        var punctuationCounts = new Dictionary<char, int>();
        long totalLength = 0;
        long commaCount = 0;

        foreach (var message in messages)
        {
            if (MessageTextRules.LastVisibleGrapheme(message) is { } ending)
            {
                if (ending.GetEmojis().Any())
                    emojiEndings++;
                else
                    endingCounts.Increment(ending);
            }
            foreach (char ch in message)
            {
                if (char.IsPunctuation(ch))
                    punctuationCounts.Increment(ch);
                if (ch == ',')
                    commaCount++;
            }
            totalLength += message.Length + SpaceAfterEachText;
        }

        MessageEndings = endingCounts
            .Select(kvp => (kvp.Key, kvp.Value))
            .ToList();
        EmojiEndingsCount = emojiEndings;
        PunctuationMarksList = punctuationCounts
            .Select(kvp => (kvp.Key, kvp.Value))
            .ToList();

        CommasFraction = totalLength == 0
            ? null
            : (double)commaCount / totalLength;
    }

    private void CalculateFingerprint(List<string> messages)
    {
        var (distribution, totalPunctuation) = BuildDistribution(PunctuationMarksList);

        var multiPunctuation = new MultiPunctuationCounts();
        int messagesWithMultiPunctuation = 0;
        foreach (var message in messages)
        {
            if (CountMultiPunctuation(message, ref multiPunctuation))
                messagesWithMultiPunctuation++;
        }

        double multiPercentage = PercentageShares.Of(messagesWithMultiPunctuation, messages.Count);

        Fingerprint = new PunctuationFingerprint
        {
            PunctuationDistribution = distribution,
            TotalPunctuationCount = totalPunctuation,
            MultiDotsCount = multiPunctuation.MultiDots,
            MultiExclamationCount = multiPunctuation.MultiExclamation,
            MultiQuestionCount = multiPunctuation.MultiQuestion,
            InterrobangCount = multiPunctuation.Interrobang,
            MultiPunctuationMessagesPercentage = multiPercentage
        };
    }

    private static (Dictionary<char, double> Distribution, int TotalPunctuation) BuildDistribution(
        IReadOnlyList<(char Char, int Count)> punctuationMarks)
    {
        var distribution = new Dictionary<char, double>();
        if (punctuationMarks.Count == 0)
            return (distribution, 0);

        int totalPunctuation = punctuationMarks.Sum(x => x.Count);
        if (totalPunctuation > 0)
        {
            foreach (var (ch, count) in punctuationMarks)
                distribution[ch] = (double)count / totalPunctuation;
        }
        return (distribution, totalPunctuation);
    }

    /// <returns>Whether the message has any run of repeated punctuation.</returns>
    private static bool CountMultiPunctuation(string message, ref MultiPunctuationCounts counts)
    {
        int multiDots = MultiDotsRegex().Count(message);
        counts.MultiDots += multiDots;
        bool flagged = multiDots > 0;

        foreach (var match in MultiExclamationOrQuestionRegex().EnumerateMatches(message))
        {
            var run = message.AsSpan(match.Index, match.Length);
            bool hasExclamation = run.Contains('!');
            bool hasQuestion = run.Contains('?');

            if (hasExclamation && hasQuestion)
                counts.Interrobang++;
            else if (hasExclamation)
                counts.MultiExclamation++;
            else
                counts.MultiQuestion++;

            flagged = true;
        }

        return flagged;
    }

    private struct MultiPunctuationCounts
    {
        public int MultiDots;
        public int MultiExclamation;
        public int MultiQuestion;
        public int Interrobang;
    }

    private void CalculateEmphasis(List<string> messages)
    {
        int shouting = 0;
        int stretching = 0;

        foreach (var message in messages)
        {
            if (MessageTextRules.IsShouting(message))
                shouting++;

            if (MessageTextRules.IsStretching(message))
                stretching++;
        }

        ShoutingMessagesCount = shouting;
        StretchingMessagesCount = stretching;
        ShoutingMessagesPercentage = PercentageShares.Of(shouting, messages.Count);
        StretchingMessagesPercentage = PercentageShares.Of(stretching, messages.Count);
    }
}
