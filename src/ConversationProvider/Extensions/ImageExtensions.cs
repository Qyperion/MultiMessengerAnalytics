using Serilog;

using System.Reflection;

namespace MultiMessengerAnalytics.ConversationProvider.Extensions;

/// <summary>Bytes go into the data URI untouched, so the server never parses an image; the browser does.</summary>
public static class ImageExtensions
{
    private static ReadOnlySpan<byte> JpegSignature => [0xFF, 0xD8, 0xFF];
    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static ReadOnlySpan<byte> Gif87Signature => "GIF87a"u8;
    private static ReadOnlySpan<byte> Gif89Signature => "GIF89a"u8;
    private static ReadOnlySpan<byte> RiffSignature => "RIFF"u8;
    private static ReadOnlySpan<byte> WebpFourCc => "WEBP"u8;
    private const int WebpFourCcOffset = 8;
    private const int LoggedSignatureLength = 12;

    extension(byte[]? imageBytes)
    {
        public string? ToImageDataUri()
        {
            if (imageBytes is not { Length: > 0 } bytes)
                return null;

            if (DetectMediaType(bytes) is not { } mediaType)
            {
                Log.Warning("Image of {Length} bytes starting {Signature} is in an unrecognized format; keeping the placeholder",
                    bytes.Length, Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, LoggedSignatureLength)));
                return null;
            }

            return $"data:{mediaType};base64,{Convert.ToBase64String(bytes)}";
        }
    }

    public static string LoadImageDataUri(string filename)
    {
        var entryAssembly = Assembly.GetEntryAssembly()
            ?? throw new InvalidOperationException($"Cannot resolve '{filename}': no entry assembly.");
        var assemblyDirectory = Path.GetDirectoryName(entryAssembly.Location) ?? AppContext.BaseDirectory;
        var imagePath = Path.Combine(assemblyDirectory, filename);

        return File.ReadAllBytes(imagePath).ToImageDataUri()
            ?? throw new InvalidDataException($"'{imagePath}' is not a JPEG, PNG, GIF or WebP image.");
    }

    private static string? DetectMediaType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(JpegSignature))
            return "image/jpeg";
        if (bytes.StartsWith(PngSignature))
            return "image/png";
        if (bytes.StartsWith(Gif87Signature) || bytes.StartsWith(Gif89Signature))
            return "image/gif";
        if (bytes.StartsWith(RiffSignature) && bytes.Length >= WebpFourCcOffset + WebpFourCc.Length
            && bytes.Slice(WebpFourCcOffset, WebpFourCc.Length).SequenceEqual(WebpFourCc))
            return "image/webp";

        return null;
    }
}
