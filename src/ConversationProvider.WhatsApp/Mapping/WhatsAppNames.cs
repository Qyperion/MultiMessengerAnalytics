using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using System.Text;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// WhatsApp knows people and chats only by name, so an id is made from the name, put into one form first: no
/// marks of direction, no "~" a phone writes before someone not in its address book, every run of spaces one space, a
/// phone number its digits alone. The same person then has the same id in every file; namesakes share it, and a
/// contact renamed in the address book becomes a new person. Imported sessions keep these ids, so the form never
/// changes.
/// </summary>
internal static class WhatsAppNames
{
    // Fewer digits than any phone number has: "1-2" stays a name.
    private const int MinPhoneDigits = 5;

    private const char NotInAddressBook = '~';

    // iPhone writes a phone number with hyphens that keep it on one line.
    private const char NonBreakingHyphen = '\u2011';

    /// <summary>As the file writes the name, without the marks of direction.</summary>
    public static string Shown(string name) => DateLines.WithoutDirectionMarks(name).Trim();

    /// <summary>The id a person or a chat of the name goes by.</summary>
    public static string IdOf(string name) => ExportIds.Of(Normalized(name));

    public static string Normalized(string name)
    {
        var spaced = OneSpaced(DateLines.WithoutDirectionMarks(name).Normalize(NormalizationForm.FormC));
        if (spaced.StartsWith(NotInAddressBook))
            spaced = spaced[1..].TrimStart(' ');

        return IsPhoneNumber(spaced) ? string.Concat(spaced.Where(char.IsAsciiDigit)) : spaced;
    }

    private static string OneSpaced(string text)
    {
        var builder = new StringBuilder(text.Length);
        var isSpacePending = false;
        foreach (var character in text)
        {
            if (character is ' ' or '\u00A0' or '\u202F' or '\t')
            {
                isSpacePending = builder.Length > 0;
                continue;
            }

            if (isSpacePending)
                builder.Append(' ');

            isSpacePending = false;
            builder.Append(character);
        }

        return builder.ToString();
    }

    private static bool IsPhoneNumber(string name)
    {
        var digits = 0;
        for (var at = 0; at < name.Length; at++)
        {
            var character = name[at];
            if (char.IsAsciiDigit(character))
                digits++;
            else if (character is not (' ' or '(' or ')' or '-' or NonBreakingHyphen) && !(character == '+' && at == 0))
                return false;
        }

        return digits >= MinPhoneDigits;
    }
}
