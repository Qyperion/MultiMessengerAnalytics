using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

using System.Collections.Frozen;
using System.Text;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;

/// <summary>A text as Signal shows it: a mention stands in the body as one placeholder character and becomes the
/// mentioned person's name with an "@", marked with who is meant; a style is marked where its words come to stand.
/// Signal never marks links or hashtags, so the analysis finds them in the text.</summary>
internal static class SignalText
{
    // Null for the style that formats nothing.
    private static readonly FrozenDictionary<string, DtoTextEntityType?> Styles = new Dictionary<string, DtoTextEntityType?>
    {
        ["NONE"] = null,
        ["BOLD"] = DtoTextEntityType.Bold,
        ["ITALIC"] = DtoTextEntityType.Italic,
        ["SPOILER"] = DtoTextEntityType.Spoiler,
        ["STRIKETHROUGH"] = DtoTextEntityType.Strikethrough,
        ["MONOSPACE"] = DtoTextEntityType.Code,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static (string Text, List<DtoTextEntity> Entities) Read(JsonElement? text, SignalPeople people, SignalDiagnostics diagnostics)
    {
        if (text is not { } value)
            return (string.Empty, []);

        var body = value.StringOf("body") ?? string.Empty;
        var mentions = new List<(int Start, int Length, string Aci)>();
        var formatted = new List<(int Start, int Length, DtoTextEntityType Type)>();
        foreach (var range in value.ItemsOf("bodyRanges"))
        {
            var (start, length) = (IndexOf(range, "start"), IndexOf(range, "length"));
            if (SignalPeople.AciOf(range.BytesOf("mentionAci")) is { } aci)
                mentions.Add((start, length, aci));
            else if (range.EnumOf("style") is { } style)
            {
                if (!Styles.TryGetValue(style, out var type))
                    diagnostics.NoteUnknownValue("bodyRange.style", style);
                else if (type is { } known && length > 0 && start <= body.Length - length)
                    formatted.Add((start, length, known));
            }
        }

        return mentions.Count == 0 && formatted.Count == 0 ? (body, []) : Marked(body, mentions, formatted, people);
    }

    // Offsets count UTF-16 code units, as a .NET string does.
    private static (string Text, List<DtoTextEntity> Entities) Marked(
        string body, List<(int Start, int Length, string Aci)> mentions, List<(int Start, int Length, DtoTextEntityType Type)> formatted,
        SignalPeople people)
    {
        mentions.Sort((left, right) => left.Start.CompareTo(right.Start));
        var text = new StringBuilder(body.Length + (mentions.Count * 16));
        var entities = new List<DtoTextEntity>(mentions.Count + formatted.Count);
        var shifts = new List<(int From, int By)>(mentions.Count);
        var position = 0;
        foreach (var (start, length, aci) in mentions)
        {
            if (start < position || start > body.Length - length)
                continue;

            text.Append(body, position, start - position);
            var user = people.MemberOf(aci);
            var shown = "@" + SignalPeople.ShownNameOf(user);
            entities.Add(new DtoTextEntity { Type = DtoTextEntityType.MentionName, Offset = text.Length, Length = shown.Length, UserId = user.Id.Id });
            text.Append(shown);
            position = start + length;
            shifts.Add((position, text.Length - position));
        }

        text.Append(body, position, body.Length - position);
        foreach (var (start, length, type) in formatted)
            entities.Add(new DtoTextEntity { Type = type, Offset = Shifted(start), Length = Shifted(start + length) - Shifted(start) });

        return (text.ToString(), [.. entities.OrderBy(entity => entity.Offset)]);

        int Shifted(int at) => at + shifts.LastOrDefault(shift => shift.From <= at).By;
    }

    private static int IndexOf(JsonElement range, string name) => range.UInt64Of(name) is { } value and <= int.MaxValue ? (int)value : 0;
}
