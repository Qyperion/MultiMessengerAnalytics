using System.Collections.Frozen;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>Telegram sends a phone as bare international digits; a hidden number arrives empty.</summary>
public static class PhoneNumber
{
    private const string MaskedMiddle = "•• ••• ••";
    private const int ShownTailDigits = 2;

    // The tail shows only while this many digits stay hidden before it; a shorter number would give itself away.
    private const int MinMaskedDigitsBeforeTail = 2;

    // ITU calling codes: "1" and "7" stand alone, these are two digits long, and every other code is three.
    private static readonly FrozenSet<string> TwoDigitCallingCodes = FrozenSet.Create(
        "20", "27", "30", "31", "32", "33", "34", "36", "39", "40", "41", "43", "44", "45", "46", "47", "48", "49",
        "51", "52", "53", "54", "55", "56", "57", "58", "60", "61", "62", "63", "64", "65", "66", "81", "82", "84",
        "86", "90", "91", "92", "93", "94", "95", "98");

    public static string International(string phone) =>
        phone.Length == 0 || phone.StartsWith('+') ? phone : "+" + phone;

    /// <summary>One fixed mask pattern, so the mask does not reveal the number's length either.</summary>
    public static string Masked(string phone)
    {
        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 0)
            return string.Empty;

        var callingCode = digits[..Math.Min(CallingCodeLength(digits), digits.Length)];
        return digits.Length - callingCode.Length < ShownTailDigits + MinMaskedDigitsBeforeTail
            ? $"+{callingCode} {MaskedMiddle}"
            : $"+{callingCode} {MaskedMiddle} {digits[^ShownTailDigits..]}";
    }

    private static int CallingCodeLength(string digits) =>
        digits[0] is '1' or '7' ? 1
        : digits.Length >= 2 && TwoDigitCallingCodes.Contains(digits[..2]) ? 2
        : 3;
}
