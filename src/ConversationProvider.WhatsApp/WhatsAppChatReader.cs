using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp;

/// <summary>The one chat of a file, read whole into entries.</summary>
internal sealed class WhatsAppChat
{
    public required WhatsAppSource Source { get; init; }

    /// <summary>The file writes its times with seconds, as its first message's line shows.</summary>
    public required bool HasSeconds { get; init; }

    /// <summary>In the order of the file, which is not always the order of time.</summary>
    public required IReadOnlyList<WhatsAppEntry> Entries { get; init; }

    /// <inheritdoc cref="ChatFile.TextEntryName"/>
    public string? TextEntryName { get; init; }

    /// <inheritdoc cref="ChatFile.Markdown"/>
    public ChatMarkdown? Markdown { get; init; }

    /// <summary>The first line of Web's <c>chat.md</c>, which names the chat.</summary>
    public string? MarkdownTitle => Markdown?.Title;

    public required WhatsAppDiagnostics Diagnostics { get; init; }

    /// <summary>Of the whole file, the archive's media too.</summary>
    public required long BytesRead { get; init; }
}

/// <summary>Reads a file of WhatsApp's "Export chat" into the entries of its chat. The whole chat is held: which of a
/// date's numbers is the day is told only by all of the file's dates.</summary>
internal static class WhatsAppChatReader
{
    public static async Task<WhatsAppChat> ReadAsync(
        Stream stream, IProgress<ExportReadProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var file = await WhatsAppContainer.ReadAsync(stream, progress, cancellationToken).ConfigureAwait(false);
        var text = file.Text;
        var dated = DatedEntries.Of(text);
        var diagnostics = new WhatsAppDiagnostics
        {
            PreambleLines = text.PreambleLines + dated.LinesBeforeFirst,
            IsCutShort = text.IsCutShort,
            CutLines = text.CutLines,
            IsDateOrderGuessed = dated.IsOrderGuessed,
        };
        diagnostics.UnknownHalfDayMarkers.UnionWith(text.UnknownHalfDayMarkers);
        diagnostics.NoteLanguages(text.PreambleLanguages);

        return new WhatsAppChat
        {
            Source = text.Source,
            HasSeconds = text.FirstStart.Shape.HasSeconds,
            Entries = WhatsAppTokens.ReadAll(dated.Entries, dated.Times, text.Source, diagnostics),
            TextEntryName = file.TextEntryName,
            Markdown = file.Markdown,
            Diagnostics = diagnostics,
            BytesRead = file.BytesRead,
        };
    }
}
