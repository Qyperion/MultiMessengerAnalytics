using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

public sealed class MessageFacts
{
    public required Message Message { get; init; }

    /// <summary>Non-forwarded, non-blank text; tokens and <see cref="LinkParseResult"/> exist only when true.</summary>
    public required bool IsText { get; init; }

    public required int TextLength { get; init; }

    /// <summary>Lowercased and interned; from the link-stripped text, so a URL is not split into fragments.</summary>
    public required string[] Words { get; init; }

    /// <summary>Of the raw text.</summary>
    public required string[] Emojis { get; init; }

    /// <summary>What word and emoji rankings count; differs from <see cref="Emojis"/> only when an emoji was glued to
    /// a URL, otherwise it is the same array.</summary>
    public required string[] EmojisWithoutLinks { get; init; }

    public required LinkParser.LinkParseResult? LinkParseResult { get; init; }

    /// <summary>Valid for any fact from a <c>WithText</c>/<c>TextFacts</c> subset: the single place that guarantee is
    /// written down, so never write <c>LinkParseResult!</c>.</summary>
    public LinkParser.LinkParseResult TextLinks => LinkParseResult!;

    public required long ReactionsCount { get; init; }

    /// <summary>The source marks every link and hashtag of a text as an entity, so they are taken from the entities
    /// alone. A source that marks only mentions (Signal) has them read from the text, beside a mention too.</summary>
    public bool EntitiesAreComplete { get; init; } = true;
}
