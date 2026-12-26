using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class RegexSearchErrorText
{
    // Shared by the chat and channel search, so pressing Search again refreshes the one toast instead of stacking more.
    public const string NotificationKey = "regex-search-error";

    public static string? Describe(Exception exception) => exception switch
    {
        RegexParseException => "The text is not a valid regular expression. Fix it, or turn off “Use regular expression”.",
        RegexMatchTimeoutException => "The regular expression takes too long to run. Try a simpler one.",
        _ => null,
    };
}
