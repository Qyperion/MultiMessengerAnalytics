using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public enum FormattingKind
{
    Bold,
    Italic,
    Underline,
    Strikethrough,
    Spoiler,
    Code,
    Quote,
    TextLink,
    CustomEmoji,
}

/// <summary>Text messages that carry each kind of formatting the source marks. A message counts once per kind, however
/// many of its fragments carry it: the habit is to format, not how much of a message.</summary>
public sealed class FormattingStatistics
{
    private readonly Dictionary<FormattingKind, int> _messagesByKind = [];
    private readonly YearlyShareTally _years = new(StatisticsConstants.TextHabits.MinTextMessagesForShare);

    public int TextMessagesCount { get; }
    public int MessagesWithAnyCount { get; }

    /// <summary>Calendar years with a text message, ascending.</summary>
    public IReadOnlyList<YearShare> ByYear { get; }

    public FormattingStatistics(MessagesCache cache)
    {
        foreach (var fact in cache.TextFacts)
        {
            var kinds = fact.Message.Entities
                .Select(entity => KindOf(entity.Type))
                .OfType<FormattingKind>()
                .Distinct()
                .ToList();

            foreach (var kind in kinds)
                _messagesByKind[kind] = _messagesByKind.GetValueOrDefault(kind) + 1;

            if (kinds.Count > 0)
                MessagesWithAnyCount++;

            _years.Add(fact.Message.Date, kinds.Count > 0);
        }

        TextMessagesCount = cache.TextFacts.Count;
        ByYear = _years.Years();
    }

    public int MessagesWith(FormattingKind kind) => _messagesByKind.GetValueOrDefault(kind);

    /// <inheritdoc cref="AnyShare"/>
    public double? ShareWith(FormattingKind kind) => _years.ShareOf(MessagesWith(kind), TextMessagesCount);

    /// <summary>0..1; null below <see cref="StatisticsConstants.TextHabits.MinTextMessagesForShare"/> text messages.</summary>
    public double? AnyShare => _years.ShareOf(MessagesWithAnyCount, TextMessagesCount);

    public double? ShareIn(int year) => ByYear.FirstOrDefault(entry => entry.Year == year)?.Share;

    public static FormattingKind? KindOf(TextEntityType type) => type switch
    {
        TextEntityType.Bold => FormattingKind.Bold,
        TextEntityType.Italic => FormattingKind.Italic,
        TextEntityType.Underline => FormattingKind.Underline,
        TextEntityType.Strikethrough => FormattingKind.Strikethrough,
        TextEntityType.Spoiler => FormattingKind.Spoiler,
        TextEntityType.Code or TextEntityType.Pre => FormattingKind.Code,
        TextEntityType.Blockquote => FormattingKind.Quote,
        TextEntityType.TextUrl => FormattingKind.TextLink,
        TextEntityType.CustomEmoji => FormattingKind.CustomEmoji,
        _ => null,
    };
}
