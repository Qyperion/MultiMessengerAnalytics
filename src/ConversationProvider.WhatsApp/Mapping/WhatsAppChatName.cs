using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using System.Text;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// The chat's name, which no line of the chat writes: Web puts it in the first line of <c>chat.md</c> after the
/// export's words, Android in its text's name after the words of its language, iPhone and a bare text only in the
/// file's own name. The name the file was uploaded under settles where the export's words end when the line or the name
/// holds the name whole, or else the name of the person the chat is with, who writes in it; a name no file tells is the
/// author of iPhone's first line, which it writes in the chat's name.
/// A name that ends as a copy's does is the chat's own unless an author goes by it without the number, or a chat known by
/// that name proves to be the same one (<see cref="WhatsAppCopies"/>).
/// </summary>
internal static partial class WhatsAppChatName
{
    public const string Fallback = "WhatsApp chat";

    private const string TitleSeparator = ": ";

    public static WhatsAppChatTitle Of(WhatsAppChat chat, string? uploadedName)
    {
        var stems = StemsOf(uploadedName);
        if (chat.MarkdownTitle is { } title && OfTitle(title, stems) is { } fromTitle)
            return new WhatsAppChatTitle(fromTitle);

        // No browser numbers a text inside an archive, so there a group's number is its own.
        if (chat.TextEntryName is { } entryName && OfTextName(StemOf(entryName), stems, chat) is { } fromText)
            return WithoutCopyNumber(fromText, chat) with { NameWithoutNumber = null };

        if (stems.Count > 0 && !NameOfNoChat().IsMatch(stems[0]) && OfFileName(stems, chat) is { Length: > 0 } fromFile)
            return WithoutCopyNumber(fromFile, chat);

        return new WhatsAppChatTitle(chat.Source == WhatsAppSource.IPhone && FirstAuthorOf(chat) is { } firstAuthor ? firstAuthor : Fallback);
    }

    private static string? OfTitle(string title, IReadOnlyList<string> stems)
    {
        foreach (var stem in stems)
        {
            if (title.EndsWith(TitleSeparator + stem, StringComparison.Ordinal))
                return stem;
        }

        var separator = title.IndexOf(TitleSeparator, StringComparison.Ordinal);
        return separator >= 0 && title[(separator + TitleSeparator.Length)..].Trim() is { Length: > 0 } name ? name : null;
    }

    // A prefix of a known language first: a file renamed on upload must not cut the chat's name short.
    private static string? OfTextName(string textName, IReadOnlyList<string> stems, WhatsAppChat chat)
    {
        if (NameOfNoChat().IsMatch(textName))
            return null;

        foreach (var prefix in WhatsAppLanguages.ChatFilePrefixes)
        {
            if (textName.StartsWith(prefix, StringComparison.Ordinal) && textName.Length > prefix.Length)
                return textName[prefix.Length..];
        }

        foreach (var stem in stems)
        {
            if (textName.EndsWith(' ' + stem, StringComparison.Ordinal))
                return stem;
        }

        return OfAnAuthor(WithAndWithoutCopyNumber(textName), chat) ?? (textName.Length > 0 ? textName : null);
    }

    /// <summary>The uploaded name without its extension, then without the number of a copy.</summary>
    private static List<string> StemsOf(string? uploadedName)
    {
        // A file saved from an iPhone carries its name decomposed ("й" as "и" and a breve), which no line of the chat
        // writes, so the name the chat is shown under would differ from the same name in its lines.
        if (uploadedName is null || StemOf(Path.GetFileName(uploadedName).Normalize(NormalizationForm.FormC)) is not { Length: > 0 } stem)
            return [];

        return WithAndWithoutCopyNumber(stem);
    }

    private static List<string> WithAndWithoutCopyNumber(string name) =>
        CopyNumber().Match(name) is { Success: true } copy ? [name, name[..copy.Index]] : [name];

    private static string StemOf(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        return (extension.Length > 0 ? fileName[..^extension.Length] : fileName).Trim();
    }

    private static string OfFileName(IReadOnlyList<string> stems, WhatsAppChat chat)
    {
        var stem = stems[0];
        foreach (var prefix in WhatsAppLanguages.FileNamePrefixes)
        {
            if (stem.StartsWith(prefix, StringComparison.Ordinal))
                return stem[prefix.Length..].Trim();
        }

        return OfAnAuthor(stems, chat) ?? stem;
    }

    // After words no list knows, a chat with one person ends with the name the person writes in it under; of two that
    // fit, the longer one. A group's own name may end so too, and more than two authors or a group's event tell a group.
    private static string? OfAnAuthor(IReadOnlyList<string> names, WhatsAppChat chat)
    {
        var authors = chat.Entries.Select(entry => entry.Author).OfType<string>().Select(WhatsAppNames.Normalized).ToHashSet(StringComparer.Ordinal);
        if (authors.Count > 2 || chat.Entries.Any(entry => entry is { Kind: WhatsAppEntryKind.Service, Service: WhatsAppServiceKind.GroupEvent }))
            return null;

        return names.SelectMany(EndsOf).FirstOrDefault(end => authors.Contains(WhatsAppNames.Normalized(end)));
    }

    /// <summary>The name, then what is left of it after each space, the longest first.</summary>
    private static IEnumerable<string> EndsOf(string name)
    {
        yield return name;
        for (var at = name.IndexOf(' ', StringComparison.Ordinal); at >= 0; at = name.IndexOf(' ', at + 1))
            yield return name[(at + 1)..];
    }

    // The number is a copy's when an author goes by the name without it and none by the whole: the partner of a chat with
    // one person, or the chat itself, the author of iPhone's first line. A partner who wrote nothing and a group on Android
    // leave it to the chats known already.
    private static WhatsAppChatTitle WithoutCopyNumber(string name, WhatsAppChat chat)
    {
        if (CopyNumber().Match(name) is not { Success: true } copy || IsAnAuthor(name))
            return new WhatsAppChatTitle(name);

        var original = name[..copy.Index];
        return IsAnAuthor(original) ? new WhatsAppChatTitle(original) : new WhatsAppChatTitle(name, NameWithoutNumber: original);

        bool IsAnAuthor(string candidate)
        {
            var key = WhatsAppNames.Normalized(candidate);
            return chat.Entries.Any(entry => entry.Author is { } author && WhatsAppNames.Normalized(author) == key);
        }
    }

    private static string? FirstAuthorOf(WhatsAppChat chat) =>
        chat.Entries is [{ Author: { } author }, ..] && WhatsAppNames.Shown(author) is { Length: > 0 } shown ? shown : null;

    // A browser writes " (1)" after the name of a file downloaded twice.
    [GeneratedRegex(@" \([0-9]{1,3}\)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CopyNumber();

    // The texts of Web's and iPhone's archives, whose names tell nothing of the chat; a Mac writes a copy's number bare.
    [GeneratedRegex(@"^_?chat(?: \([0-9]{1,3}\)| [0-9]{1,3})?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NameOfNoChat();
}

/// <param name="NameWithoutNumber">Set while nothing tells whether the number <paramref name="Name"/> ends with is the
/// chat's own or a browser's.</param>
internal readonly record struct WhatsAppChatTitle(string Name, string? NameWithoutNumber = null)
{
    /// <inheritdoc cref="ExportConversation.CopyOfNameId"/>
    public string? CopyOfNameId => NameWithoutNumber is { } name ? WhatsAppNames.IdOf(name) : null;
}
