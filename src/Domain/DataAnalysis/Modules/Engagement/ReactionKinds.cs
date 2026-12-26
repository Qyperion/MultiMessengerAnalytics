using MultiMessengerAnalytics.Domain.Models;

using System.Text;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

public enum ReactionKind
{
    Laugh,
    Love,
    Agreement,
    Delight,
    Sadness,
    Anger,
    Surprise,
    Other,
    Custom,
}

/// <summary>Each listed emoji belongs to one kind; an emoji the lists leave out is <see cref="ReactionKind.Other"/>,
/// and a custom one, an opaque id with no glyph to read, is <see cref="ReactionKind.Custom"/>. Variation selectors and
/// skin tones are ignored, so "❤" and "❤️" are one emoji.</summary>
public static class ReactionKinds
{
    public static IReadOnlyList<ReactionKind> All { get; } = Enum.GetValues<ReactionKind>();

    private static readonly Dictionary<ReactionKind, string[]> Listed = new()
    {
        [ReactionKind.Laugh] = ["😁", "🤣", "😂", "😆", "😄", "😅", "😹", "🤪"],
        [ReactionKind.Love] = ["❤", "❤‍🔥", "🥰", "😍", "😘", "💋", "💘", "🤗", "💕", "💖", "💗", "🫶", "😻", "♥"],
        [ReactionKind.Agreement] = ["👍", "👌", "🤝", "✅", "🫡", "🙏"],
        [ReactionKind.Delight] = ["🔥", "💯", "🏆", "🆒", "😎", "🎉", "🤩", "🍾", "⚡", "💪", "🙌", "👏"],
        [ReactionKind.Sadness] = ["😢", "😭", "💔", "😞", "😔", "🥺", "😿", "☹", "🙁", "😥"],
        [ReactionKind.Anger] = ["🤬", "😡", "😠", "👎", "🖕", "🤮"],
        [ReactionKind.Surprise] = ["😱", "🤯", "😮", "😲", "😯", "😳", "🙀", "😨", "👀", "🙈", "🙉", "🙊"],
    };

    private static readonly Dictionary<string, ReactionKind> KindByEmoji = Listed
        .SelectMany(entry => entry.Value.Select(emoji => (Emoji: Bare(emoji), Kind: entry.Key)))
        .ToDictionary(entry => entry.Emoji, entry => entry.Kind, StringComparer.Ordinal);

    /// <summary>Empty for <see cref="ReactionKind.Other"/> and <see cref="ReactionKind.Custom"/>, which take what no list
    /// names.</summary>
    public static IReadOnlyList<string> EmojiOf(ReactionKind kind) => Listed.GetValueOrDefault(kind, []);

    public static ReactionKind Of(Reaction reaction) => reaction.IsCustomEmoji ? ReactionKind.Custom : Of(reaction.Emoji);

    public static ReactionKind Of(string emoji) => KindByEmoji.GetValueOrDefault(Bare(emoji), ReactionKind.Other);

    private const int VariationSelector16 = 0xFE0F;
    private const int LightestSkinTone = 0x1F3FB;
    private const int DarkestSkinTone = 0x1F3FF;

    private static string Bare(string emoji)
    {
        var bare = new StringBuilder(emoji.Length);
        foreach (var rune in emoji.EnumerateRunes())
        {
            if (rune.Value is VariationSelector16 or >= LightestSkinTone and <= DarkestSkinTone)
                continue;
            bare.Append(rune.ToString());
        }
        return bare.ToString();
    }
}

public sealed class ReactionKindCounts
{
    private readonly int[] _counts = new int[ReactionKinds.All.Count];

    public static ReactionKindCounts Empty { get; } = new();

    public int Total { get; private set; }

    public int this[ReactionKind kind] => _counts[(int)kind];

    /// <returns>0..1; 0 without a reaction.</returns>
    public double ShareOf(ReactionKind kind) => Total > 0 ? (double)this[kind] / Total : 0;

    internal void Add(ReactionKind kind, int count)
    {
        _counts[(int)kind] += count;
        Total += count;
    }
}
