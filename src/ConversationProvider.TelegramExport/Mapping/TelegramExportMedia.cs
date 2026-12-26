using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

/// <summary>Which media a message carries shows only in which keys it has; the <c>photo</c> and <c>file</c> values are
/// paths or a "not included" note, and tell nothing about the kind.</summary>
internal static class TelegramExportMedia
{
    private static readonly string[] OtherMediaKeys =
    [
        "game_title", "game_description", "game_link", "invoice_information", "giveaway_information",
        "giveaway_results", "rich_message", "paid_stars_amount", "todo_list",
    ];

    public static DtoMedia Read(JsonElement message, TelegramExportDiagnostics diagnostics)
    {
        if (message.Has("photo"))
            return new DtoMedia { Type = DtoMediaType.Photo, Size = message.Int64OrDigitsOf("photo_file_size") ?? 0 };

        if (message.Has("file"))
            return ReadFile(message);

        if (message.Has("location_information"))
            return new DtoMedia { Type = DtoMediaType.Geo };

        if (message.Has("contact_information"))
            return new DtoMedia { Type = DtoMediaType.Contact };

        if (message.Has("poll"))
            return new DtoMedia { Type = DtoMediaType.Poll, Poll = ReadPoll(message.Of("poll"), diagnostics) };

        foreach (var key in OtherMediaKeys)
        {
            if (message.Has(key))
                return new DtoMedia { Type = DtoMediaType.Other };
        }

        return new DtoMedia();
    }

    // The export tells neither a quiz nor a poll of several answers apart from a plain one.
    private static DtoPoll? ReadPoll(JsonElement? poll, TelegramExportDiagnostics diagnostics)
    {
        if (poll is not { ValueKind: JsonValueKind.Object } asked)
            return null;

        var answers = asked.ItemsOf("answers").Where(answer => answer.ValueKind == JsonValueKind.Object).ToList();
        var totalVoters = (int?)asked.Int64OrDigitsOf("total_voters");
        // Where Telegram keeps the votes from the account, the export writes a zero for every answer beside those who voted.
        var areVotesTold = totalVoters is not > 0 || answers.Any(answer => answer.Int64OrDigitsOf("voters") > 0);

        return new DtoPoll
        {
            Question = TelegramExportText.WordsOf(asked, "question", diagnostics),
            IsClosed = asked.IsTrue("closed"),
            TotalVoters = totalVoters,
            Options =
            [
                .. answers.Select(answer => new DtoPollOption
                {
                    Text = TelegramExportText.WordsOf(answer, "text", diagnostics),
                    Voters = areVotesTold ? (int?)answer.Int64OrDigitsOf("voters") : null,
                    IsChosen = answer.IsTrue("chosen"),
                }),
            ],
        };
    }

    private static DtoMedia ReadFile(JsonElement message) => new()
    {
        Type = message.StringOf("media_type") switch
        {
            "sticker" => DtoMediaType.Sticker,
            "animation" => DtoMediaType.Gif,
            "video_file" => DtoMediaType.Video,
            "video_message" => DtoMediaType.VideoMsg,
            "voice_message" => DtoMediaType.VoiceMsg,
            "audio_file" => DtoMediaType.Audio,
            // A file sent as a document has no media type, exactly where the live provider falls back to the mime type.
            _ => MediaMimeType.Sniff(message.StringOf("mime_type")),
        },
        Size = message.Int64OrDigitsOf("file_size") ?? 0,
        FileName = message.StringOf("file_name"),
        DurationSeconds = message.DoubleOf("duration_seconds") ?? 0,
        StickerAltEmoji = message.StringOf("sticker_emoji"),
    };
}
