using System.Globalization;

namespace MultiMessengerAnalytics.Application.Styling;

public readonly record struct HexColor(byte R, byte G, byte B)
{
    private const int Notation = 7;

    /// <summary>False for anything but <c>#rrggbb</c>, a short <c>#rgb</c> included.</summary>
    public static bool TryParse(string? text, out HexColor color)
    {
        if (text is not { Length: Notation } || text[0] != '#'
            || !int.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
        {
            color = default;
            return false;
        }

        color = new HexColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }

    public static HexColor Parse(string text) =>
        TryParse(text, out var color) ? color : throw new FormatException($"Not a #rrggbb color: {text}");

    /// <param name="ratio">0 keeps the color, 1 is white.</param>
    public HexColor TowardWhite(double ratio, MidpointRounding rounding)
    {
        byte Mixed(byte channel) => (byte)Math.Round(channel + (byte.MaxValue - channel) * ratio, rounding);
        return new HexColor(Mixed(R), Mixed(G), Mixed(B));
    }

    public double RelativeLuminance => 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);

    /// <summary>In degrees; null for a grey, which has none.</summary>
    public double? Hue
    {
        get
        {
            double red = R / 255.0, green = G / 255.0, blue = B / 255.0;
            double max = Math.Max(red, Math.Max(green, blue));
            double delta = max - Math.Min(red, Math.Min(green, blue));
            if (delta == 0)
                return null;

            double sector = max == red ? (green - blue) / delta : max == green ? (blue - red) / delta + 2 : (red - green) / delta + 4;
            return (sector * 60 + 360) % 360;
        }
    }

    /// <param name="alpha">0..1.</param>
    public string ToRgba(double alpha) =>
        string.Create(CultureInfo.InvariantCulture, $"rgba({R}, {G}, {B}, {alpha:0.###})");

    public override string ToString() => $"#{R:x2}{G:x2}{B:x2}";

    private static double Linear(byte channel)
    {
        var c = channel / 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
