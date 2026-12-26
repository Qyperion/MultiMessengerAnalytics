using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Debug;

/// <summary>Takes a message's facts, links and text rules from the pipeline, so they match the real computation; only the
/// letter and punctuation counts are its own, by the char tests the writing pattern uses.</summary>
public static class MessageParseDebug
{
    public static IReadOnlyList<MessageParseDebugInfo> Build(
        IReadOnlyCollection<Message> messages, StatisticsConfiguration configuration)
    {
        var facts = MessageFactsBuilder.BuildAll(
            messages, AnalysisParallelism.For(CancellationToken.None), configuration.Tells(SourceData.TextEntities));
        var rows = new List<MessageParseDebugInfo>(facts.Count);
        foreach (var fact in facts)
            rows.Add(Map(fact, configuration));

        return rows;
    }

    private static MessageParseDebugInfo Map(MessageFacts fact, StatisticsConfiguration configuration)
    {
        var message = fact.Message;
        var textWithoutLinks = fact.LinkParseResult?.TextWithoutLinks ?? string.Empty;
        var clearedText = textWithoutLinks.Trim();
        var (uppercase, lowercase, punctuation) = AnalyzeChars(clearedText);

        return new MessageParseDebugInfo
        {
            Date = message.Date,
            FromId = message.FromId,
            IsForwarded = message.IsForwarded,
            IsText = fact.IsText,
            Text = message.Text ?? string.Empty,
            TextLength = fact.TextLength,
            Words = fact.Words,
            Sentences = fact.IsText ? SentenceSplitter.Split(clearedText) : [],
            Emojis = fact.Emojis,
            EmojisWithoutLinks = fact.EmojisWithoutLinks,
            Links = fact.IsText ? LinkParser.ResolveLinks(message, fact.TextLinks, fact.EntitiesAreComplete) : [],
            TextWithoutLinks = textWithoutLinks,
            UppercaseLetters = uppercase,
            LowercaseLetters = lowercase,
            FirstChar = clearedText.Length > 0 ? clearedText[0].ToString() : string.Empty,
            LastChar = MessageTextRules.LastVisibleGrapheme(clearedText) ?? string.Empty,
            Punctuation = punctuation,
            MediaType = message.Media.Type,
            MediaSizeBytes = message.Media.Size.Bytes,
            CallType = message.Call.Type,
            CallDurationSeconds = message.Call.Duration,
            Reactions = [.. message.Reactions.Select(r => new ReactionDebugInfo(r.Emoji, r.Count, r.IsCustomEmoji))],
            ReactionsCount = fact.ReactionsCount,
            ReplyToMessageId = message.ReplyToMessageId ?? string.Empty,
            EditDate = message.EditDate,
            Category = MessageClassifier.Classify(fact, configuration),
            // Each rule gets its statistic's input: raw text for questions, link-stripped text for emphasis.
            IsQuestion = fact.IsText && MessageTextRules.IsQuestion(message.Text),
            IsShouting = fact.IsText && MessageTextRules.IsShouting(clearedText),
            IsStretching = fact.IsText && MessageTextRules.IsStretching(clearedText),
            IsMicro = fact.IsText && configuration.IsMicro(fact.TextLength),
            IsLong = fact.IsText && configuration.IsLong(fact.TextLength),
        };
    }

    private static (int Uppercase, int Lowercase, IReadOnlyList<CharCountDebugInfo> Punctuation) AnalyzeChars(string text)
    {
        int uppercase = 0;
        int lowercase = 0;
        Dictionary<char, int>? punctuation = null;

        foreach (var character in text)
        {
            if (char.IsUpper(character))
                uppercase++;
            else if (char.IsLower(character))
                lowercase++;

            if (char.IsPunctuation(character))
            {
                punctuation ??= [];
                punctuation.Increment(character);
            }
        }

        var punctuationList = punctuation is null
            ? (IReadOnlyList<CharCountDebugInfo>)[]
            : punctuation.Select(kvp => new CharCountDebugInfo(kvp.Key, kvp.Value)).ToList();

        return (uppercase, lowercase, punctuationList);
    }
}
