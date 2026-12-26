using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram.Mapping;

/// <summary>
/// Lines Meta writes among a chat's messages for what was done in it, under the name of whoever did it and in English
/// whatever the account's language, naming people by display name, by username, as "You" or as "A contact". They are
/// told by the built-in list alone, never learned from the archive, and a group's own lines only in a group, where a
/// person's words of that shape are least likely. A group's lines of who came or went and of its new name are events,
/// read by <see cref="InstagramMemberEvents"/>.
/// </summary>
internal static partial class InstagramServiceLines
{
    public static bool IsServiceLine(string content, bool isGroup) =>
        (isGroup && GroupLine().IsMatch(content)) || AnyChatLine().IsMatch(content);

    [GeneratedRegex(
        @"^(?:.{1,64} (?:added a participant|changed the group photo|created the group)\.|You voted for .+|This poll is no longer available\.)$",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex GroupLine();

    [GeneratedRegex(
        @"^(?:.{1,64} changed the theme to .+|This account can't receive your message because they don't allow new message requests from everyone\.)$",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AnyChatLine();
}
