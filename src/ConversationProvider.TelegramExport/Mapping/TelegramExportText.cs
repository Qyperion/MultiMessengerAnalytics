using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

/// <summary>The export cuts a message's text into typed pieces, plain ones included, and gives no offsets: the text
/// is the pieces joined, and an entity starts where the pieces before it end.</summary>
internal static class TelegramExportText
{
    private const string PlainPiece = "plain";

    private static readonly FrozenDictionary<string, DtoTextEntityType> EntityTypes = new Dictionary<string, DtoTextEntityType>(StringComparer.Ordinal)
    {
        ["mention"] = DtoTextEntityType.Mention,
        ["mention_name"] = DtoTextEntityType.MentionName,
        ["link"] = DtoTextEntityType.Url,
        ["text_link"] = DtoTextEntityType.TextUrl,
        ["hashtag"] = DtoTextEntityType.Hashtag,
        ["bot_command"] = DtoTextEntityType.BotCommand,
        ["code"] = DtoTextEntityType.Code,
        ["pre"] = DtoTextEntityType.Pre,
        ["spoiler"] = DtoTextEntityType.Spoiler,
        ["custom_emoji"] = DtoTextEntityType.CustomEmoji,
        ["bold"] = DtoTextEntityType.Bold,
        ["italic"] = DtoTextEntityType.Italic,
        ["underline"] = DtoTextEntityType.Underline,
        ["strikethrough"] = DtoTextEntityType.Strikethrough,
        ["blockquote"] = DtoTextEntityType.Blockquote,
        ["phone"] = DtoTextEntityType.Other,
        ["email"] = DtoTextEntityType.Other,
        ["bank_card"] = DtoTextEntityType.Other,
        ["cashtag"] = DtoTextEntityType.Other,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static (string Text, List<DtoTextEntity> Entities) Read(JsonElement message, TelegramExportDiagnostics diagnostics)
    {
        var pieces = message.Of("text_entities") is { ValueKind: JsonValueKind.Array } entities
            ? entities
            : message.Of("text");

        return ReadPieces(pieces, diagnostics) ?? (string.Empty, []);
    }

    /// <summary>The words of a field written as a message's text is: a string, or pieces where it has any marks.</summary>
    /// <returns>Null when the field is neither.</returns>
    public static string? WordsOf(JsonElement element, string name, TelegramExportDiagnostics diagnostics) =>
        ReadPieces(element.Of(name), diagnostics)?.Text;

    private static (string Text, List<DtoTextEntity> Entities)? ReadPieces(JsonElement? pieces, TelegramExportDiagnostics diagnostics) => pieces switch
    {
        { ValueKind: JsonValueKind.String } plain => (plain.GetString() ?? string.Empty, []),
        { ValueKind: JsonValueKind.Array } list => Join(list, diagnostics),
        _ => null,
    };

    private static (string Text, List<DtoTextEntity> Entities) Join(JsonElement pieces, TelegramExportDiagnostics diagnostics)
    {
        var text = new StringBuilder();
        var entities = new List<DtoTextEntity>();

        foreach (var piece in pieces.EnumerateArray())
        {
            if (piece.ValueKind == JsonValueKind.String)
            {
                text.Append(piece.GetString());
                continue;
            }

            var pieceText = piece.StringOf("text") ?? string.Empty;
            var type = piece.StringOf("type");
            if (type is not null && type != PlainPiece)
                entities.Add(ToEntity(piece, type, offset: text.Length, pieceText.Length, diagnostics));

            text.Append(pieceText);
        }

        return (text.ToString(), entities);
    }

    private static DtoTextEntity ToEntity(JsonElement piece, string type, int offset, int length, TelegramExportDiagnostics diagnostics)
    {
        if (!EntityTypes.TryGetValue(type, out var entityType))
        {
            entityType = DtoTextEntityType.Other;
            diagnostics.UnknownEntityTypes.Add(type);
        }

        return new DtoTextEntity
        {
            Type = entityType,
            Offset = offset,
            Length = length,
            Url = entityType == DtoTextEntityType.TextUrl ? piece.StringOf("href") ?? string.Empty : string.Empty,
            UserId = entityType == DtoTextEntityType.MentionName && piece.Int64OrDigitsOf("user_id") is { } userId
                ? userId.ToString(CultureInfo.InvariantCulture)
                : string.Empty,
        };
    }
}
