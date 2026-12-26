using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Debug;

public sealed record MessageParseSummary(
    int Messages,
    int TextMessages,
    int TotalWords,
    int DistinctWords,
    int TotalSentences,
    int TotalEmojis,
    int TotalLinks,
    int DistinctHosts,
    int MediaMessages,
    ByteSize TotalMediaSize,
    int Calls,
    long TotalCallSeconds,
    int EditedMessages,
    int Replies,
    long TotalReactions,
    int Questions,
    int Shouting,
    int Stretching,
    IReadOnlyList<(MessageCompositionCategory Category, int Count)> CategoryCounts)
{
    public static readonly MessageParseSummary Empty = new Accumulator().Build();

    public static MessageParseSummary Of(IEnumerable<MessageParseDebugInfo> rows)
    {
        var accumulator = new Accumulator();
        foreach (var row in rows)
            accumulator.Add(row);

        return accumulator.Build();
    }

    public sealed class Accumulator
    {
        private readonly HashSet<string> _distinctWords = new(StringComparer.Ordinal);
        private readonly HashSet<string> _distinctHosts = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<MessageCompositionCategory, int> _categoryCounts = [];
        private int _messages, _textMessages, _totalWords, _totalSentences, _totalEmojis, _totalLinks;
        private int _mediaMessages, _calls, _edited, _replies, _questions, _shouting, _stretching;
        private long _mediaSize, _callSeconds, _reactions;

        public void Add(MessageParseDebugInfo row)
        {
            _messages++;
            if (row.IsText)
                _textMessages++;

            _totalWords += row.Words.Count;
            _totalSentences += row.Sentences.Count;
            _totalEmojis += row.Emojis.Count;
            _totalLinks += row.Links.Count;
            _reactions += row.ReactionsCount;

            foreach (var word in row.Words)
                _distinctWords.Add(word);
            foreach (var link in row.Links)
                _distinctHosts.Add(link.Host);

            if (row.MediaType != MediaType.None)
            {
                _mediaMessages++;
                _mediaSize += row.MediaSizeBytes;
            }

            if (row.CallType != CallType.None)
            {
                _calls++;
                _callSeconds += row.CallDurationSeconds;
            }

            if (row.EditDate.HasValue)
                _edited++;
            if (!string.IsNullOrEmpty(row.ReplyToMessageId))
                _replies++;
            if (row.IsQuestion)
                _questions++;
            if (row.IsShouting)
                _shouting++;
            if (row.IsStretching)
                _stretching++;

            _categoryCounts.Increment(row.Category);
        }

        public MessageParseSummary Build() => new(
            _messages, _textMessages, _totalWords, _distinctWords.Count,
            _totalSentences, _totalEmojis, _totalLinks, _distinctHosts.Count,
            _mediaMessages, new ByteSize(_mediaSize), _calls, _callSeconds,
            _edited, _replies, _reactions, _questions, _shouting, _stretching,
            [.. _categoryCounts.OrderByDescending(entry => entry.Value).Select(entry => (entry.Key, entry.Value))]);
    }
}
