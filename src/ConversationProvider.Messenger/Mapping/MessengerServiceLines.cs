using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger.Mapping;

/// <summary>
/// Meta writes lines of its own among the messages, in the language of the account's interface, naming a person by the
/// first word of their name or by the whole of it. A line with nothing beside it is told only by the lists of languages
/// built in here, never learned from the archive: "Hi, Pat." has the very shape of a line of the service, and a rule
/// learned from it would take people's words away. The line Meta writes where an attachment is not in the export is
/// learned as well: its author's name, then an ending that stood beside a shared link at least twice.
/// </summary>
internal sealed partial class MessengerServiceLines
{
    private const string OwnActor = "You";
    private const string UnknownActor = "A contact";

    // The Ukrainian lines are an archive's; the English ones are not checked against one.
    private static readonly NamedLine[] ServiceLines =
    [
        new("Ви та ", " тепер друзі."),
        new("Привітайтеся з ", "."),
        new(string.Empty, " надіслав вам запрошення в Messenger."),
        new(string.Empty, " надіслала вам запрошення в Messenger."),
        new("You and ", " are now friends."),
        new("You are now friends with ", "."),
        new("Say hi to your new Facebook friend, ", "."),
    ];

    private static readonly string[] OwnPlaceholders =
    [
        "Ви надіслали вкладення", "Ви надіслали посилання", "You sent an attachment", "You sent a link",
    ];

    private static readonly string[] BuiltInEndings =
    [
        " надіслав вкладення", " надіслала вкладення", " надіслав посилання", " надіслала посилання",
        " sent an attachment", " sent a link",
    ];

    private readonly Dictionary<string, int> _sharesByEnding = new(StringComparer.Ordinal);
    private HashSet<string> _endings = new(BuiltInEndings, StringComparer.Ordinal);

    /// <summary>Learns from a whole chat before any of it is mapped, so what it teaches holds for itself and every
    /// chat after it.</summary>
    public void Learn(IEnumerable<ThreadMessage> messages)
    {
        foreach (var message in messages)
        {
            if (message.Raw is not { Share: not null, Content: { } content })
                continue;

            var line = MetaPlaceholderLines.LineOf(content);
            var name = FirstWordOf(message.SenderName);
            if (name.Length > 0 && line.Length > name.Length && line.StartsWith(name, StringComparison.Ordinal) && line[name.Length] == ' ')
            {
                var ending = line[name.Length..];
                _sharesByEnding[ending] = _sharesByEnding.GetValueOrDefault(ending) + 1;
            }
        }

        _endings = new HashSet<string>(
            BuiltInEndings.Concat(_sharesByEnding
                .Where(pair => pair.Value >= MetaPlaceholderLines.MinShares && pair.Key.Length >= MetaPlaceholderLines.MinEndingLength)
                .Select(pair => pair.Key)),
            StringComparer.Ordinal);
    }

    /// <param name="names">The chat's people by their whole names and by the first words of them.</param>
    public static bool IsServiceLine(string content, IReadOnlySet<string> names)
    {
        foreach (var line in ServiceLines)
        {
            if (content.Length > line.Prefix.Length + line.Suffix.Length
                && content.StartsWith(line.Prefix, StringComparison.Ordinal)
                && content.EndsWith(line.Suffix, StringComparison.Ordinal)
                && names.Contains(content[line.Prefix.Length..^line.Suffix.Length]))
            {
                return true;
            }
        }

        return WholeLine().IsMatch(content);
    }

    /// <summary>A line of what was done in a group, under the name of whoever did it: the first word of their name, the
    /// whole of it, "You" or "A contact". Only the English lines are known, none of them checked against an archive.</summary>
    public static bool IsGroupLine(string content, string authorName) =>
        content == "This poll is no longer available." || IsActionOf(content, authorName, GroupAction());

    /// <summary>A line of what was done in any chat — a nickname, the theme, the quick reaction — under the name of
    /// whoever did it, as <see cref="IsGroupLine"/> reads it.</summary>
    public static bool IsAnyChatLine(string content, string authorName) => IsActionOf(content, authorName, AnyChatAction());

    private static bool IsActionOf(string content, string authorName, Regex action)
    {
        foreach (var actor in (ReadOnlySpan<string>)[FirstWordOf(authorName), authorName.Trim(), OwnActor, UnknownActor])
        {
            if (actor.Length > 0
                && content.Length > actor.Length + 1
                && content.StartsWith(actor, StringComparison.Ordinal)
                && content[actor.Length] == ' '
                && action.IsMatch(content.AsSpan(actor.Length + 1)))
            {
                return true;
            }
        }

        return false;
    }

    public bool IsPlaceholder(string content, string authorName)
    {
        if (IsOwnPlaceholder(content))
            return true;

        var line = MetaPlaceholderLines.LineOf(content);
        foreach (var ending in _endings)
        {
            if (line.EndsWith(ending, StringComparison.Ordinal) && line.Length > ending.Length)
            {
                var name = line[..^ending.Length];
                if (string.Equals(name, FirstWordOf(authorName), StringComparison.Ordinal)
                    || string.Equals(name, authorName.Trim(), StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The line the owner's own attachments carry.</summary>
    public static bool IsOwnPlaceholder(string content) => Array.IndexOf(OwnPlaceholders, MetaPlaceholderLines.LineOf(content)) >= 0;

    /// <summary>Each name as it is and the first word of it.</summary>
    public static HashSet<string> NameFormsOf(IEnumerable<string> names)
    {
        var forms = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            forms.Add(name.Trim());
            forms.Add(FirstWordOf(name));
        }

        forms.Remove(string.Empty);
        return forms;
    }

    private static string FirstWordOf(string name)
    {
        var trimmed = name.Trim();
        var end = trimmed.IndexOf(' ', StringComparison.Ordinal);
        return end < 0 ? trimmed : trimmed[..end];
    }

    // A line that names no one, in any chat.
    [GeneratedRegex(@"^You are now connected on Messenger\.?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WholeLine();

    // What follows the one who did it. A group call that someone starts is the call itself, with a length, so only those
    // who join it, and a start that came without one, are lines.
    [GeneratedRegex(
        @"^(?:(?:left|joined|created) the group|changed the group photo|added .+ to the group|removed .+ from the group|named the group .+|created a poll: .+|joined the (?:video )?call|started a (?:video )?call)\.?$",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex GroupAction();

    [GeneratedRegex(
        @"^(?:set the nickname for .+ to .+|set (?:your|his|her|their)(?: own)? nickname to .+|cleared the nickname for .+|cleared (?:your|his|her|their)(?: own)? nickname|changed the (?:chat )?theme.*|set the quick (?:reaction|emoji) to .+)\.?$",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AnyChatAction();

    private readonly record struct NamedLine(string Prefix, string Suffix);
}
