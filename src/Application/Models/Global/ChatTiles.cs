using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <param name="Share">0..1 of the messages of all the tiles.</param>
/// <param name="Color">The tiles' one color, the paler the smaller the chat.</param>
public sealed record ChatTile(string DialogId, string Name, int Messages, double Share, string Color);

/// <summary>A tile per chat that has messages, the busiest first: every chat, with no tail folded away.</summary>
public sealed record ChatTiles(IReadOnlyList<ChatTile> Tiles)
{
    /// <summary>A chat of a single message still reads as a tile of the color.</summary>
    public const double PalestStrength = 0.25;

    public static ChatTiles Empty { get; } = new([]);

    /// <summary>Chats of equal size keep the order they came in.</summary>
    public static ChatTiles Of(IEnumerable<(string DialogId, string Name, int Messages)> chats, string color)
    {
        var ranked = chats.Where(chat => chat.Messages > 0).OrderByDescending(chat => chat.Messages).ToList();
        if (ranked.Count == 0)
            return Empty;

        long total = ranked.Sum(chat => (long)chat.Messages);
        int largest = ranked[0].Messages;
        var tileColor = HexColor.Parse(color);
        return new ChatTiles(
        [
            .. ranked.Select(chat => new ChatTile(
                chat.DialogId,
                chat.Name,
                chat.Messages,
                (double)chat.Messages / total,
                tileColor.TowardWhite(1 - StrengthOf(chat.Messages, largest), MidpointRounding.AwayFromZero).ToString())),
        ]);
    }

    /// <summary>Null for a click on the gap between the tiles, which belongs to the treemap's root and has no id.</summary>
    public ChatTile? OfDialog(string? dialogId) => dialogId is null ? null : Tiles.FirstOrDefault(tile => tile.DialogId == dialogId);

    // By the root, as a tile's side grows: a linear shade would leave all but the few busiest chats equally pale.
    private static double StrengthOf(int messages, int largest) =>
        PalestStrength + (1 - PalestStrength) * Math.Sqrt((double)messages / largest);
}
