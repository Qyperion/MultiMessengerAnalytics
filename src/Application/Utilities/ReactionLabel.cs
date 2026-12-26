using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class ReactionLabel
{
    /// <summary>Custom emoji have no standard glyph; the analytics fold them all into this one entry.</summary>
    public const string CustomEmojiGlyph = "🎨";

    public const string CustomEmojiLabel = $"{CustomEmojiGlyph} Custom";
    public const string CustomEmojiHint = "All custom (premium) emoji combined";

    public static string Glyph(string emoji, bool isCustomEmoji) => isCustomEmoji ? CustomEmojiGlyph : emoji;

    public static string WithCount(string emoji, bool isCustomEmoji, long count) =>
        $"{Glyph(emoji, isCustomEmoji)} {NumberFormat.Integer(count)}";

    /// <summary>"—" for none.</summary>
    public static string Ranked(IEnumerable<ReactionCount> reactions) =>
        string.Join(" · ", reactions.Select(reaction => WithCount(reaction.Emoji, reaction.IsCustomEmoji, reaction.Count))) is { Length: > 0 } text
            ? text
            : Placeholder.Missing;
}
