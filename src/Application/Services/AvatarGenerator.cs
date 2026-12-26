using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>An SVG, so the viewer's browser draws the initials and the server needs no fonts installed.</summary>
public class AvatarGenerator : IAvatarGenerator
{
    private const int ImageSize = 160;
    private const int FontSize = 80;

    // Past two initials the font shrinks, so the row stays as wide as two full-size letters instead of overflowing.
    private const int FullSizeInitials = 2;

    private const string FontFamilies = "Arial, 'Liberation Sans', 'DejaVu Sans', 'Noto Sans', sans-serif";

    private const float MinBrightnessContrast = 0.5f;

    // AntDesign's outline "user" icon, the glyph a list draws for a chat without a photo, for a name of no letters.
    private const string PersonGlyphPath = "M858.5 763.6a374 374 0 0 0-80.6-119.5 375.63 375.63 0 0 0-119.5-80.6c-.4-.2-.8-.3-1.2-.5C719.5 518 760 444.7 760 362c0-137-111-248-248-248S264 225 264 362c0 82.7 40.5 156 102.8 201.1-.4.2-.8.3-1.2.5-44.8 18.9-85 46-119.5 80.6a375.63 375.63 0 0 0-80.6 119.5A371.7 371.7 0 0 0 136 901.8a8 8 0 0 0 8 8.2h60c4.4 0 7.9-3.5 8-7.8 2-77.2 33-149.5 87.8-204.3 56.7-56.7 132-87.9 212.2-87.9s155.5 31.2 212.2 87.9C779 752.7 810 825 812 902.2c.1 4.4 3.6 7.8 8 7.8h60a8 8 0 0 0 8-8.2c-1-47.8-10.9-94.3-29.5-138.2zM512 534c-45.9 0-89.1-17.9-121.6-50.4S340 407.9 340 362c0-45.9 17.9-89.1 50.4-121.6S466.1 190 512 190s89.1 17.9 121.6 50.4S684 316.1 684 362c0 45.9-17.9 89.1-50.4 121.6S557.9 534 512 534z";
    private const string PersonGlyphViewBox = "64 64 896 896";
    private const int PersonGlyphSize = 72;

    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly Rgb Foreground = new(255, 255, 255);

    public string GenerateAvatar(DtoUser user)
    {
        string initials = InitialsOf(user.FullName);

        var svg = new XElement(Svg + "svg",
            new XAttribute("width", ImageSize),
            new XAttribute("height", ImageSize),
            new XAttribute("viewBox", $"0 0 {ImageSize} {ImageSize}"),
            new XElement(Svg + "rect",
                new XAttribute("width", ImageSize),
                new XAttribute("height", ImageSize),
                new XAttribute("fill", GetBackgroundColor(user).ToHex())));

        svg.Add(initials.Length > 0 ? InitialsText(initials) : PersonGlyph());

        var svgBytes = Encoding.UTF8.GetBytes(svg.ToString(SaveOptions.DisableFormatting));
        return $"data:image/svg+xml;base64,{Convert.ToBase64String(svgBytes)}";
    }

    private static XElement InitialsText(string initials) =>
        new(Svg + "text",
            new XAttribute("x", ImageSize / 2),
            new XAttribute("y", ImageSize / 2),
            new XAttribute("text-anchor", "middle"),
            new XAttribute("dominant-baseline", "central"),
            new XAttribute("font-family", FontFamilies),
            new XAttribute("font-size", FontSize * FullSizeInitials / Math.Max(initials.Length, FullSizeInitials)),
            new XAttribute("fill", Foreground.ToHex()),
            initials);

    private static XElement PersonGlyph() =>
        new(Svg + "svg",
            new XAttribute("x", (ImageSize - PersonGlyphSize) / 2),
            new XAttribute("y", (ImageSize - PersonGlyphSize) / 2),
            new XAttribute("width", PersonGlyphSize),
            new XAttribute("height", PersonGlyphSize),
            new XAttribute("viewBox", PersonGlyphViewBox),
            new XElement(Svg + "path",
                new XAttribute("d", PersonGlyphPath),
                new XAttribute("fill", Foreground.ToHex())));

    /// <summary>Empty for a name of no letters (a phone number, emoji alone): such a name is drawn as the person glyph.</summary>
    public static string InitialsOf(string fullName)
    {
        string[] words = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        char[] capitalLetters = words.Select(word => word.FirstOrDefault(char.IsLetter))
            .Where(c => c != '\0').Select(char.ToUpper).ToArray();
        return new string(capitalLetters);
    }

    private static Rgb GetBackgroundColor(DtoUser user)
    {
        var hashSource = user.FullName;
        float foregroundBrightness = Foreground.Brightness;

        Rgb backgroundColor;
        do
        {
            hashSource += user.Id;
            var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(hashSource));
            backgroundColor = new Rgb(hashBytes[0], hashBytes[1], hashBytes[2]);
        } while (Math.Abs(foregroundBrightness - backgroundColor.Brightness) < MinBrightnessContrast);

        return backgroundColor;
    }

    private readonly record struct Rgb(byte R, byte G, byte B)
    {
        // Perceptual (Rec. 601) luma — HSL lightness treats green and yellow as equally bright, which our eyes don't.
        public float Brightness => (R * 0.299f + G * 0.587f + B * 0.114f) / 256f;

        public string ToHex() => $"#{Convert.ToHexString([R, G, B])}";
    }
}
