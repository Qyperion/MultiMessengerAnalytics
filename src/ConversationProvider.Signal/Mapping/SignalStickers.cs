using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;

/// <summary>Signal names a pack by sixteen random bytes and a sticker by its number in the pack; the export gives the
/// pack no title.</summary>
internal static class SignalStickers
{
    public static DtoMedia Of(JsonElement? sticker)
    {
        var media = new DtoMedia
        {
            Type = DtoMediaType.Sticker,
            Size = SignalMedia.SizeOf(sticker?.ObjectOf("data")),
            StickerAltEmoji = sticker?.StringOf("emoji"),
        };
        if (sticker is { } value && value.BytesOf("packId") is { Length: >= sizeof(long) } pack)
        {
            media.StickerSetId = BinaryPrimitives.ReadInt64LittleEndian(pack);
            media.StickerId = IdOf(pack, value.UInt64Of("stickerId") ?? 0);
        }

        return media;
    }

    // The number alone repeats in every pack.
    private static long IdOf(byte[] pack, ulong number)
    {
        var key = new byte[pack.Length + sizeof(ulong)];
        pack.CopyTo(key, 0);
        BinaryPrimitives.WriteUInt64LittleEndian(key.AsSpan(pack.Length), number);
        return BinaryPrimitives.ReadInt64LittleEndian(SHA256.HashData(key));
    }
}
