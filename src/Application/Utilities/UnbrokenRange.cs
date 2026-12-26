namespace MultiMessengerAnalytics.Application.Utilities;

public static class UnbrokenRange
{
    private const char NoBreakSpace = '\u00A0';
    private const char WordJoiner = '\u2060';

    /// <summary>No-break spaces and a word joiner after the dash keep a range such as "Mar 2021 – Jun 2022" on one line
    /// where the text around it wraps.</summary>
    public static string Of(string range) => range.Replace(' ', NoBreakSpace).Replace("–", $"–{WordJoiner}");
}
