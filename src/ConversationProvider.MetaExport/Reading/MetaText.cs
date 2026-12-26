using System.Text;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;

/// <summary>Meta writes each byte of a text's UTF-8 as a character of its own (<c>Ð\u009f</c> for "П"), so every
/// text of a chat file is read back as Latin-1 bytes and decoded again.</summary>
internal static class MetaText
{
    private const char LastAscii = '\u007f';
    private const char LastLatin1 = 'ÿ';

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>A text not of that shape stays as written.</summary>
    public static string Repair(string text)
    {
        var isAscii = true;
        foreach (var character in text)
        {
            if (character > LastLatin1)
                return text;

            isAscii &= character <= LastAscii;
        }

        if (isAscii)
            return text;

        try
        {
            return StrictUtf8.GetString(Encoding.Latin1.GetBytes(text));
        }
        catch (DecoderFallbackException)
        {
            return text;
        }
    }
}
