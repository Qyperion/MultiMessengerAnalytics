namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>A code stays a string: "04712" is a different code from "4712".</summary>
public static class SignInInput
{
    // E.164 caps an international number at 15 digits; 8 is about the shortest country code plus subscriber number.
    private const int MinPhoneLength = 8;
    private const int MaxPhoneLength = 15;
    private const string PhoneSeparators = "-().";
    private const string InternationalCallPrefix = "00";

    public static string? PhoneDigits(string? raw)
    {
        if (raw is null)
            return null;

        var compact = string.Concat(raw.Where(c => !char.IsWhiteSpace(c) && !PhoneSeparators.Contains(c)));
        var digits = compact.StartsWith('+') ? compact[1..]
            : compact.StartsWith(InternationalCallPrefix, StringComparison.Ordinal) ? compact[InternationalCallPrefix.Length..]
            : compact;
        return IsDigits(digits, MinPhoneLength, MaxPhoneLength) ? digits : null;
    }

    /// <param name="length">Null when the provider did not tell it: any digits go, and the provider checks them.</param>
    public static string? CodeDigits(string? raw, int? length)
    {
        if (raw is null)
            return null;

        var digits = string.Concat(raw.Where(c => !char.IsWhiteSpace(c)));
        return IsDigits(digits, length ?? 1, length ?? int.MaxValue) ? digits : null;
    }

    /// <summary>A word or a phrase: its case and the spaces between its words are part of it.</summary>
    public static string? CodeText(string? raw) => raw?.Trim() is { Length: > 0 } text ? text : null;

    private static bool IsDigits(string value, int minLength, int maxLength) =>
        value.Length >= minLength && value.Length <= maxLength && value.All(char.IsAsciiDigit);
}
