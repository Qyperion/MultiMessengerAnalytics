namespace MultiMessengerAnalytics.Domain.Models;

// The comparison orders media by kind for a sortable column, while record equality compares the full attachment.
#pragma warning disable MA0097
public record Media : IComparable
#pragma warning restore MA0097
{
    public MediaType Type { get; set; }
    public ByteSize Size { get; set; }

    /// <summary>0 = unknown or non-timed media.</summary>
    public double DurationSeconds { get; set; }

    public string FileName { get; set; } = string.Empty;

    /// <summary>For <see cref="MediaType.WebLink"/> previews.</summary>
    public string Url { get; set; } = string.Empty;

    public string StickerAltEmoji { get; set; } = string.Empty;

    /// <summary>The sticker's document id; null off stickers and where the source does not tell it.</summary>
    public long? StickerId { get; set; }

    /// <summary>With <see cref="StickerSetAccessHash"/>, enough to ask the provider for the sticker's pack.</summary>
    public long? StickerSetId { get; set; }

    public long? StickerSetAccessHash { get; set; }

    public Poll? Poll { get; set; }

    public string DiceEmoji { get; set; } = string.Empty;
    public int DiceValue { get; set; }

    public int CompareTo(object? obj)
    {
        if (obj is Media m)
            return Type.CompareTo(m.Type);

        return 0;
    }
}
