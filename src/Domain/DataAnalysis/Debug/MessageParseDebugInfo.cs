using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Debug;

public sealed record MessageParseDebugInfo
{
    public required DateTime Date { get; init; }
    public required string FromId { get; init; }
    public required bool IsForwarded { get; init; }

    public required bool IsText { get; init; }

    public required string Text { get; init; }
    public required int TextLength { get; init; }

    public required IReadOnlyList<string> Words { get; init; }

    public required IReadOnlyList<string> Sentences { get; init; }

    public required IReadOnlyList<string> Emojis { get; init; }

    public required IReadOnlyList<string> EmojisWithoutLinks { get; init; }

    public required IReadOnlyList<LinkInfo> Links { get; init; }

    public required string TextWithoutLinks { get; init; }

    public required int UppercaseLetters { get; init; }
    public required int LowercaseLetters { get; init; }

    public required string FirstChar { get; init; }
    public required string LastChar { get; init; }

    public required IReadOnlyList<CharCountDebugInfo> Punctuation { get; init; }

    public required MediaType MediaType { get; init; }
    public required long MediaSizeBytes { get; init; }
    public required CallType CallType { get; init; }
    public required int CallDurationSeconds { get; init; }

    public required IReadOnlyList<ReactionDebugInfo> Reactions { get; init; }
    public required long ReactionsCount { get; init; }

    public required string ReplyToMessageId { get; init; }
    public required DateTime? EditDate { get; init; }

    public required MessageCompositionCategory Category { get; init; }

    public required bool IsQuestion { get; init; }
    public required bool IsShouting { get; init; }
    public required bool IsStretching { get; init; }
    public required bool IsMicro { get; init; }
    public required bool IsLong { get; init; }
}

public sealed record ReactionDebugInfo(string Emoji, int Count, bool IsCustomEmoji);

public sealed record CharCountDebugInfo(char Symbol, int Count);
