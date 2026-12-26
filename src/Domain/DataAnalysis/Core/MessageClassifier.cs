using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

internal static class MessageClassifier
{
    public static MessageCompositionCategory Classify(MessageFacts fact, StatisticsConfiguration configuration)
    {
        var message = fact.Message;

        if (message.Call is { Type: not CallType.None })
            return MessageCompositionCategory.Call;

        var mediaType = message.Media.Type;
        if (mediaType is MediaType.VoiceMsg or MediaType.VideoMsg)
            return MessageCompositionCategory.VoiceVideo;

        if (mediaType is not MediaType.None and not MediaType.WebLink)
            return MessageCompositionCategory.Media;

        if (message.IsForwarded)
            return MessageCompositionCategory.Forwarded;

        if (!message.IsTextMessage)
            return mediaType == MediaType.WebLink ? MessageCompositionCategory.Link : MessageCompositionCategory.Other;

        var text = message.Text;
        if (mediaType == MediaType.WebLink || HasLink(fact))
            return MessageCompositionCategory.Link;

        if (IsEmojiOnly(text, fact.Emojis))
            return MessageCompositionCategory.EmojiOnly;

        if (configuration.IsMicro(fact.TextLength))
            return MessageCompositionCategory.MicroText;

        if (configuration.IsLong(fact.TextLength))
            return MessageCompositionCategory.LongText;

        return MessageCompositionCategory.NormalText;
    }

    private static bool IsEmojiOnly(string text, string[] emojis)
    {
        if (emojis.Length == 0)
            return false;

        int emojiCharCount = emojis.Sum(emoji => emoji.Length);
        int visibleCharCount = text.Count(character => !char.IsWhiteSpace(character));
        return visibleCharCount > 0 && emojiCharCount == visibleCharCount;
    }

    // The links Media → Links by host counts: a hidden text link counts, a product name ("ASP.NET") does not.
    private static bool HasLink(MessageFacts fact) =>
        fact.LinkParseResult is { } links && LinkParser.ResolveLinks(fact.Message, links, fact.EntitiesAreComplete).Count > 0;
}
