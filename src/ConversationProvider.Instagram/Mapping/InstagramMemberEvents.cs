using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram.Mapping;

/// <param name="Members">The people the line names, as it names them; empty for a leave, which is its author's own.</param>
/// <param name="NamesTheOwner">The line names the account's owner, as "you".</param>
internal sealed record InstagramMemberLine(DtoMembershipEventType Type, IReadOnlyList<string> Members, bool NamesTheOwner, string? NewTitle);

/// <summary>
/// A group's lines of who was added, who left or was removed and of its new name, read as its events. Meta writes each
/// under whoever did it; an addition or a removal lists its people as "A, B and C", the owner among them as "you", and
/// those it does not name as "N others", who are left out.
/// </summary>
internal static partial class InstagramMemberEvents
{
    private const string You = "you";

    // The longest first, so a list's last comma and its "and" are one separator.
    private static readonly string[] ListSeparators = [", and ", ", ", " and "];

    /// <returns>Null for a line of no such event.</returns>
    public static InstagramMemberLine? LineOf(string content)
    {
        if (LeftLine().IsMatch(content))
            return new InstagramMemberLine(DtoMembershipEventType.Left, [], NamesTheOwner: false, NewTitle: null);

        if (AddedLine().Match(content) is { Success: true } added)
            return Listed(DtoMembershipEventType.Joined, added.Groups["people"].Value);

        if (RemovedLine().Match(content) is { Success: true } removed)
            return Listed(DtoMembershipEventType.Left, removed.Groups["people"].Value);

        return NamedLine().Match(content) is { Success: true } named
            ? new InstagramMemberLine(DtoMembershipEventType.TitleChanged, [], NamesTheOwner: false, named.Groups["title"].Value)
            : null;
    }

    private static InstagramMemberLine Listed(DtoMembershipEventType type, string people)
    {
        var names = people.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new InstagramMemberLine(
            type,
            [.. names.Where(name => !string.Equals(name, You, StringComparison.Ordinal) && !Others().IsMatch(name))],
            names.Contains(You, StringComparer.Ordinal),
            NewTitle: null);
    }

    [GeneratedRegex(@"^.{1,64} left the group\.$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LeftLine();

    [GeneratedRegex(@"^.{1,64}? added (?<people>.+) to the group\.?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AddedLine();

    [GeneratedRegex(@"^.{1,64}? removed (?<people>.+) from the group\.$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RemovedLine();

    [GeneratedRegex(@"^.{1,64}? named the group (?<title>.+)\.$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NamedLine();

    [GeneratedRegex(@"^[0-9]+ others?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Others();
}
