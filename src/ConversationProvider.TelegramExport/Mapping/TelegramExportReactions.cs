using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

/// <param name="IsEveryReactorListed">The listed reactors add up to the reaction counts.</param>
/// <param name="LatestReactionLocalTime">In the exporting computer's local time, as the export writes it.</param>
internal sealed record TelegramExportReactionSet(
    List<DtoReaction> Reactions, bool IsEveryReactorListed, string? LatestReactionLocalTime)
{
    public static TelegramExportReactionSet None { get; } = new([], IsEveryReactorListed: false, LatestReactionLocalTime: null);
}

internal static class TelegramExportReactions
{
    private const string UnavailablePicture = "(unavailable)";

    public static TelegramExportReactionSet Read(JsonElement message)
    {
        var reactions = new List<DtoReaction>();
        var totalCount = 0L;
        var listedCount = 0L;
        string? latestLocalTime = null;

        foreach (var reaction in message.ItemsOf("reactions"))
        {
            var count = reaction.Int64OrDigitsOf("count") ?? 0;
            var reactorIds = new List<string>();
            foreach (var reactor in reaction.ItemsOf("recent"))
            {
                listedCount++;
                if (reactor.StringOf("date") is { } date && string.CompareOrdinal(date, latestLocalTime) > 0)
                    latestLocalTime = date;

                // Channels and anonymous admins react too; like the live provider, only people are attributed.
                var userId = TelegramExportPeer.UserIdOf(reactor.StringOf("from_id"));
                if (userId.Length > 0 && !reactorIds.Contains(userId, StringComparer.Ordinal))
                    reactorIds.Add(userId);
            }

            var type = reaction.StringOf("type");
            reactions.Add(new DtoReaction
            {
                Emoji = EmojiOf(type, reaction),
                Count = (int)Math.Clamp(count, 0, int.MaxValue),
                IsCustomEmoji = type == "custom_emoji",
                ReactorUserIds = reactorIds,
            });
            totalCount += count;
        }

        return reactions.Count == 0
            ? TelegramExportReactionSet.None
            : new TelegramExportReactionSet(reactions, listedCount == totalCount, latestLocalTime);
    }

    private static string EmojiOf(string? type, JsonElement reaction) => type switch
    {
        "emoji" => reaction.StringOf("emoji") ?? DtoReaction.UnknownEmoji,
        // In place of the emoji's id Telegram Desktop writes where it saved its picture, or nothing when it saved none.
        "custom_emoji" => reaction.StringOf("document_id") is { Length: > 0 } picture and not UnavailablePicture
            ? ExportIds.Of(picture)
            : DtoReaction.UnknownCustomEmoji,
        "paid" => DtoReaction.PaidStarEmoji,
        _ => DtoReaction.UnknownEmoji,
    };
}
