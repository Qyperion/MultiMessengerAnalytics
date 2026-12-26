using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;
using MultiMessengerAnalytics.ConversationProvider.Messenger.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Messenger.Reading;
using MultiMessengerAnalytics.ConversationProvider.MetaExport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;

using System.Collections.Frozen;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger;

/// <summary>A Messenger account's chats come in two archives, each a part of one export: the regular export of the
/// account's information, and the download of secure storage, which holds the chats encrypted end to end. A chat
/// encrypted at some point is in both, its messages from before in the first.</summary>
public static class MessengerExportParts
{
    public const int Export = 1;
    public const int SecureStorage = 2;
}

/// <summary>Turns either archive of a Messenger account, read as it arrives, into the provider's own models: one chat in
/// memory at a time, the media and every other section passed over unread. The first chat file tells which archive it
/// is.</summary>
public static partial class MessengerArchiveReader
{
    private const string Inbox = "inbox";
    private const string ArchivedThreads = "archived_threads";

    // Seen in exports of 2026 and taken as archived chats are, though no archive has shown what Meta keeps there.
    private const string LegacyThreads = "legacy_threads";

    // Chats from people the account never accepted, and those Messenger filtered out of them: passed over unread.
    private const string MessageRequests = "message_requests";
    private const string FilteredThreads = "filtered_threads";

    private static readonly ArchivePaths ChatPaths = new(Inbox, AccountExportChatAssembler.CutoverBox, ArchivedThreads, LegacyThreads, MessageRequests, FilteredThreads);

    // "ip" is the sender's address: known, so that it is not reported as new, and never read.
    internal static readonly FrozenSet<string> ExportMessageKeys =
        ThreadFile.SharedMessageKeys.Union(["ai_stickers", "files", "ip"]).ToFrozenSet(StringComparer.Ordinal);

    public static async Task<ExportSummary> ReadAsync(
        Stream stream,
        IExportCorpusSink sink,
        IProgress<ExportReadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(sink);

        var pump = new Pump(new ZipStreamReader(stream), sink, progress, new MessengerDiagnostics());
        return await pump.ReadAsync(cancellationToken).ConfigureAwait(false);
    }

    // Secure storage keeps each chat as a JSON file at the archive's root, as the download of 2026-11 did, or in a folder
    // "messages" there, as those of 2024 to 2026 did, and the files sent in a folder "media" beside them, a JSON one among
    // them no chat. An archive packed anew after the browser unpacked it holds all of it in one folder more: there a chat
    // goes by the number its file's name ends with, as the regular export has JSON files of its own in such places. A Mac
    // that packs it adds a folder "__MACOSX" with a file of its own for each chat, under the chat's name after "._".
    [GeneratedRegex(@"^(?:messages/)?[^/]+\.json$|^(?!media/|__MACOSX/)[^/]+/(?:messages/)?[^/]+_[0-9]+\.json$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SecureStorageChatPath();

    private enum ArchiveKind
    {
        Unknown,
        Export,
        SecureStorage,
    }

    private sealed class Pump(
        ZipStreamReader archive, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, MessengerDiagnostics diagnostics)
        : MetaArchivePump(archive, sink, progress, ChatPaths, ExportMessageKeys, diagnostics)
    {
        private readonly MessengerDiagnostics _diagnostics = diagnostics;
        private readonly AccountExportChatAssembler _exportAssembler = new(diagnostics, new MessengerServiceLines());
        private readonly SecureStorageChatAssembler _secureStorageAssembler = new(diagnostics);
        private readonly MetaOwnerVotes _owner = new();

        private ArchiveKind _kind;

        protected override async ValueTask TakeAsync(ZipStreamEntry entry, CancellationToken cancellationToken)
        {
            switch (Classify(entry, out var file))
            {
                case ArchiveEntryKind.ChatJson when _kind != ArchiveKind.SecureStorage:
                    _kind = ArchiveKind.Export;
                    await TakeChatFileAsync(entry, file, cancellationToken).ConfigureAwait(false);
                    break;

                case ArchiveEntryKind.ChatHtml:
                    TakeHtmlChatFile();
                    break;

                case ArchiveEntryKind.Other when _kind != ArchiveKind.Export && SecureStorageChatPath().IsMatch(entry.Name):
                    await TakeSecureStorageFileAsync(entry, cancellationToken).ConfigureAwait(false);
                    break;
            }
        }

        protected override bool IsOtherMessengersFolder(string? topFolder) => ExportOrigins.IsInstagramActivity(topFolder);

        protected override bool SkipsBox(string box) =>
            string.Equals(box, MessageRequests, StringComparison.Ordinal) || string.Equals(box, FilteredThreads, StringComparison.Ordinal);

        protected override async ValueTask ReadThreadAsync(MetaThread thread, CancellationToken cancellationToken)
        {
            if (_exportAssembler.Identify(thread) is not { } roles)
                return;

            _owner.Observe(roles, thread.Participants);
            if (_exportAssembler.Assemble(thread, roles) is { } chat)
                await WriteAsync(chat, roles.Title, cancellationToken).ConfigureAwait(false);
        }

        protected override ExportSummary Summary()
        {
            var ownerName = _owner.Derived;
            return _diagnostics.Summary() with
            {
                Part = _kind == ArchiveKind.SecureStorage ? MessengerExportParts.SecureStorage : MessengerExportParts.Export,
                Owner = ownerName is null ? null : MetaPeople.UserOf(ownerName),
                IsOwnerDerived = ownerName is not null,
                UnknownMessageTypes = [.. _diagnostics.UnknownMessageTypes],
            };
        }

        // Each file of secure storage is a whole chat, so it is read and handed over at once.
        private async ValueTask TakeSecureStorageFileAsync(ZipStreamEntry entry, CancellationToken cancellationToken)
        {
            SecureStorageThread? thread;
            try
            {
                var content = entry.OpenRead();
                await using var closing = content.ConfigureAwait(false);
                thread = await SecureStorageChatFile.ReadAsync(content, _diagnostics.UnknownKeys, cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException ex)
            {
                // The file's name is the name of a person.
                throw new MetaExportFormatException(MetaExportFormatProblem.Damaged, innerException: ex);
            }

            if (thread is null)
                return;

            _kind = ArchiveKind.SecureStorage;
            NoteWholeChatFile();
            if (_secureStorageAssembler.Identify(thread) is not { } roles)
                return;

            _owner.Observe(roles, thread.Participants);
            if (_secureStorageAssembler.Assemble(thread, roles) is { } chat)
                await WriteAsync(chat, roles.Title, cancellationToken).ConfigureAwait(false);
        }
    }
}
