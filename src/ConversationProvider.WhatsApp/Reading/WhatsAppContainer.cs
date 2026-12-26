using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Text;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

/// <summary>A chat's text and what else its file holds.</summary>
internal sealed class ChatFile
{
    public required ChatText Text { get; init; }

    /// <summary>The name of the text's entry in the archive, without the folders an archive packed again puts it in; null
    /// for a bare text.</summary>
    public string? TextEntryName { get; init; }

    /// <summary>Web's <c>chat.md</c>; null where the file has none.</summary>
    public ChatMarkdown? Markdown { get; init; }

    public required long BytesRead { get; init; }
}

/// <summary>
/// Opens a chat's file: a ZIP archive — Web's <c>chat.txt</c> and <c>chat.md</c>, Android's or iPhone's text with
/// the media beside it — or the bare text. The archive is read entry by entry as it arrives and nothing is written to
/// disk: media is passed over. An archive or a text of another messenger is turned down
/// with its name, so the sign-in can point to the provider that reads it.
/// </summary>
internal static class WhatsAppContainer
{
    private const int LookedAtBytes = 4096;

    private const string WebTextName = "chat.txt";
    private const string WebMarkdownName = "chat.md";
    private const string IPhoneTextName = "_chat.txt";
    private const string TextExtension = ".txt";

    public static async Task<ChatFile> ReadAsync(Stream stream, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var start = await FileStart.ReadAsync(stream, LookedAtBytes, cancellationToken).ConfigureAwait(false);
        if (ZipStreamReader.BeginsArchive(start.Bytes.Span))
            return await ReadArchiveAsync(new ZipStreamReader(start.File), progress, cancellationToken).ConfigureAwait(false);

        if (!start.IsText)
            throw new WhatsAppFormatException(WhatsAppFormatProblem.NotText);

        if (ExportOrigins.MessengerOfText(start.Bytes.Span) is { } messenger)
            throw OtherMessenger(messenger);

        using var lines = new TextLineReader(start.File);
        var tally = new ExportReadTally(progress, () => lines.BytesRead);
        tally.Report();
        var read = await ChatLines.ReadAsync(lines, isWebText: false, tally.ReportIfFarRead, cancellationToken).ConfigureAwait(false);
        var text = read.Chat ?? throw new WhatsAppFormatException(read.Problem ?? WhatsAppFormatProblem.NotWhatsAppExport);
        tally.Report();
        return new ChatFile { Text = text, BytesRead = lines.BytesRead };
    }

    private static async Task<ChatFile> ReadArchiveAsync(ZipStreamReader archive, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken)
    {
        var tally = new ExportReadTally(progress, () => archive.BytesRead);
        tally.Report();
        ChatText? text = null;
        ZipStreamEntry? textEntry = null;
        var isTextNameKnown = false;
        ChatMarkdown? markdown = null;
        string? otherMessenger = null;
        var problem = WhatsAppFormatProblem.NotWhatsAppExport;
        while (await archive.ReadNextEntryAsync(cancellationToken).ConfigureAwait(false) is { } entry)
        {
            tally.ReportIfFarRead();
            if (entry.Name.EndsWith('/'))
                continue;

            var fileName = FileNameOf(entry.Name);
            otherMessenger ??= ExportOrigins.MessengerOfEntry(entry.Name);
            if (fileName == WebMarkdownName && markdown is null)
            {
                markdown = await ReadMarkdownAsync(entry, cancellationToken).ConfigureAwait(false);
                continue;
            }

            // A text the chat's own name tells wins over one only found to start with a date: Android keeps any text
            // file sent in the chat beside it.
            var isNameKnown = IsChatTextName(fileName);
            var mayBeChat = isNameKnown || (fileName.EndsWith(TextExtension, StringComparison.OrdinalIgnoreCase) && fileName == entry.Name);
            if (mayBeChat && (text is null || (isNameKnown && !isTextNameKnown)))
            {
                var read = await ReadChatAsync(entry, isWebText: fileName == WebTextName, tally, cancellationToken).ConfigureAwait(false);
                if (read.Chat is { } chat)
                    (text, textEntry, isTextNameKnown) = (chat, entry, isNameKnown);
                else if (read.Problem is { } found and not WhatsAppFormatProblem.NotWhatsAppExport)
                    problem = found;
            }
        }

        await archive.SkipToEndAsync(cancellationToken).ConfigureAwait(false);
        if (text is null || textEntry is null)
            throw otherMessenger is not null ? OtherMessenger(otherMessenger) : new WhatsAppFormatException(problem);

        tally.Report();
        return new ChatFile
        {
            Text = text,
            TextEntryName = FileNameOf(textEntry.Name),
            Markdown = markdown,
            BytesRead = archive.BytesRead,
        };
    }

    private static async Task<ChatTextRead> ReadChatAsync(ZipStreamEntry entry, bool isWebText, ExportReadTally tally, CancellationToken cancellationToken)
    {
        var content = entry.OpenRead();
        await using (content.ConfigureAwait(false))
        {
            using var lines = new TextLineReader(content);
            return await ChatLines.ReadAsync(lines, isWebText, tally.ReportIfFarRead, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<ChatMarkdown> ReadMarkdownAsync(ZipStreamEntry entry, CancellationToken cancellationToken)
    {
        var content = entry.OpenRead();
        await using (content.ConfigureAwait(false))
        {
            using var lines = new TextLineReader(content);
            return await ChatMarkdown.ReadAsync(lines, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool IsChatTextName(string fileName) =>
        fileName is WebTextName or IPhoneTextName
        || (fileName.EndsWith(TextExtension, StringComparison.OrdinalIgnoreCase)
            && WhatsAppLanguages.ChatFilePrefixes.Any(prefix => fileName.StartsWith(prefix, StringComparison.Ordinal)));

    private static string FileNameOf(string entryName) =>
        entryName.LastIndexOf('/') is var slash and >= 0 ? entryName[(slash + 1)..] : entryName;

    private static WhatsAppFormatException OtherMessenger(string messenger) =>
        new(WhatsAppFormatProblem.OtherMessenger, $"It is of {messenger}.");
}
