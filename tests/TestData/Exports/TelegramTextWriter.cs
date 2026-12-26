using MultiMessengerAnalytics.TestData.Scenario;

using System.Text.Json;

namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>The export cuts a text into pieces at its marks and writes it twice: as <c>text</c>, plain pieces as strings,
/// and as <c>text_entities</c>, every piece an object.</summary>
internal static class TelegramTextWriter
{
    public static void Write(Utf8JsonWriter json, string text, IReadOnlyList<TextMark> marks)
    {
        var pieces = Cut(text, marks);
        if (marks.Count == 0)
        {
            json.WriteString("text", text);
        }
        else
        {
            json.WriteStartArray("text");
            foreach (var (mark, piece) in pieces)
            {
                if (mark is null)
                    json.WriteStringValue(piece);
                else
                    WriteEntity(json, mark, piece);
            }

            json.WriteEndArray();
        }

        json.WriteStartArray("text_entities");
        foreach (var (mark, piece) in pieces)
        {
            if (mark is null)
            {
                json.WriteStartObject();
                json.WriteString("type", "plain");
                json.WriteString("text", piece);
                json.WriteEndObject();
            }
            else
            {
                WriteEntity(json, mark, piece);
            }
        }

        json.WriteEndArray();
    }

    private static List<(TextMark? Mark, string Text)> Cut(string text, IReadOnlyList<TextMark> marks)
    {
        var pieces = new List<(TextMark?, string)>();
        var at = 0;
        foreach (var mark in marks.OrderBy(mark => mark.Start))
        {
            if (mark.Start < at || mark.Start + mark.Length > text.Length)
                throw new InvalidOperationException($"The mark at {mark.Start} overlaps another or runs past the text.");
            if (mark.Start > at)
                pieces.Add((null, text[at..mark.Start]));

            pieces.Add((mark, text.Substring(mark.Start, mark.Length)));
            at = mark.Start + mark.Length;
        }

        if (at < text.Length)
            pieces.Add((null, text[at..]));

        return pieces;
    }

    private static void WriteEntity(Utf8JsonWriter json, TextMark mark, string text)
    {
        json.WriteStartObject();
        json.WriteString("type", TypeOf(mark.Kind));
        json.WriteString("text", text);
        if (mark is { Kind: MarkKind.HiddenLink, Url: { } url })
            json.WriteString("href", url);
        if (mark is { Kind: MarkKind.NameMention, Person: { } person })
            json.WriteNumber("user_id", person.Id);
        json.WriteEndObject();
    }

    private static string TypeOf(MarkKind kind) => kind switch
    {
        MarkKind.Link => "link",
        MarkKind.HiddenLink => "text_link",
        MarkKind.Mention => "mention",
        MarkKind.NameMention => "mention_name",
        MarkKind.Hashtag => "hashtag",
        MarkKind.BotCommand => "bot_command",
        MarkKind.Bold => "bold",
        MarkKind.Italic => "italic",
        MarkKind.Code => "code",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No entity type of the export is known for this mark."),
    };
}
