using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram.Mapping;

/// <summary>
/// Where an attachment is not in the export, and beside every shared reel or post, Meta writes a line of its own as the
/// message's text, in the language of the account's interface: "Pat sent an attachment." from others, "You sent an
/// attachment." from the owner. The lines are learned from the archive itself rather than from a list of languages:
/// a text that comes with reels and posts more often than alone is one, and what most of them end with is how the
/// others' lines end.
/// </summary>
internal sealed class AttachmentPlaceholders
{
    // A name or a username before the common ending.
    private const int MaxNameLength = 64;

    // The languages of the archives seen, for a chat read before the archive has taught anything. A shared story has a
    // line of its own, which no reel or post teaches.
    private static readonly string[] BuiltInOwnLines = ["You sent an attachment", "Ви надіслали вкладення", "You shared a story"];
    private static readonly string[] BuiltInEndings = [" sent an attachment", " надсилає вкладення", " shared a story"];

    private readonly Dictionary<string, LineCount> _counts = new(StringComparer.Ordinal);
    private HashSet<string> _lines = new(BuiltInOwnLines, StringComparer.Ordinal);
    private HashSet<string> _ownLines = new(BuiltInOwnLines, StringComparer.Ordinal);
    private HashSet<string> _linesNamingNoSender = new(BuiltInOwnLines, StringComparer.Ordinal);
    private string[] _endings = BuiltInEndings;

    /// <summary>Learns from a whole chat before any of it is mapped, so what it teaches holds for itself and every
    /// chat after it.</summary>
    public void Learn(IEnumerable<ThreadMessage> messages)
    {
        foreach (var message in messages)
        {
            if (message.Raw.Content is not { } content)
                continue;

            var line = MetaPlaceholderLines.LineOf(content);
            var count = _counts.GetValueOrDefault(line);
            if (InstagramShares.IsReelOrPost(message.Raw.Share))
                _counts[line] = count with { WithShare = count.WithShare + 1, NamesSender = count.NamesSender || Names(line, message.SenderName) };
            else if (!message.Raw.HasAttachment)
                _counts[line] = count with { Alone = count.Alone + 1 };
        }

        Recompute();
    }

    public bool IsPlaceholder(string content)
    {
        var line = MetaPlaceholderLines.LineOf(content);
        if (_lines.Contains(line))
            return true;

        foreach (var ending in _endings)
        {
            if (line.EndsWith(ending, StringComparison.Ordinal) && line.Length - ending.Length <= MaxNameLength)
                return true;
        }

        return false;
    }

    /// <summary>The line the owner's own attachments carry.</summary>
    public bool IsOwn(string content) => _ownLines.Contains(MetaPlaceholderLines.LineOf(content));

    /// <summary>The same as far as one of only two people is meant: the partner's line names them, by a name or a username,
    /// and the owner's says "you". In a group a nickname could pass for that word.</summary>
    public bool IsOwnOfTwo(string content) => _linesNamingNoSender.Contains(MetaPlaceholderLines.LineOf(content));

    private static bool Names(string line, string sender)
    {
        var firstName = sender.Split(' ', 2)[0];
        var firstWord = line.Split(' ', 2)[0];
        return (firstName.Length > 0 && line.StartsWith(firstName, StringComparison.Ordinal))
            || firstWord.All(letter => letter is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '_');
    }

    private void Recompute()
    {
        var learned = _counts
            .Where(pair => pair.Value.WithShare >= MetaPlaceholderLines.MinShares && pair.Value.Alone <= pair.Value.WithShare)
            .Select(pair => pair.Key)
            .ToList();

        _lines = new HashSet<string>(BuiltInOwnLines.Concat(learned), StringComparer.Ordinal);
        _ownLines = new HashSet<string>(BuiltInOwnLines, StringComparer.Ordinal);
        _linesNamingNoSender = new HashSet<string>(BuiltInOwnLines.Concat(learned.Where(line => !_counts[line].NamesSender)), StringComparer.Ordinal);
        _endings = BuiltInEndings;

        // Until the others' lines show how they end, a line learned may be anyone's.
        if (CommonEndingOf(learned) is not { } ending)
            return;

        _endings = [.. BuiltInEndings, ending];
        _ownLines.UnionWith(learned.Where(line => !Array.Exists(_endings, end => line.EndsWith(end, StringComparison.Ordinal))));
    }

    // The longest ending, from a word on, that at least half of the lines share: the others' lines are most of them,
    // each with its own name before the same words; the owner's line shares only the last word with them.
    private static string? CommonEndingOf(IReadOnlyList<string> lines)
    {
        if (lines.Count < 2)
            return null;

        var linesByEnding = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            foreach (var ending in WordEndingsOf(line).Distinct(StringComparer.Ordinal))
                linesByEnding[ending] = linesByEnding.GetValueOrDefault(ending) + 1;
        }

        var needed = Math.Max(2, (lines.Count + 1) / 2);
        return linesByEnding
            .Where(pair => pair.Value >= needed && pair.Key.Length >= MetaPlaceholderLines.MinEndingLength)
            .Select(pair => pair.Key)
            .OrderByDescending(ending => ending.Length)
            .ThenBy(ending => ending, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static IEnumerable<string> WordEndingsOf(string line)
    {
        for (var index = line.IndexOf(' ', StringComparison.Ordinal); index >= 0; index = line.IndexOf(' ', index + 1))
            yield return line[index..];
    }

    private readonly record struct LineCount(int WithShare, int Alone, bool NamesSender);
}
