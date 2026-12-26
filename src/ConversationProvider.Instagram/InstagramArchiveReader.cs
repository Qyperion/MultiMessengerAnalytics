using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;
using MultiMessengerAnalytics.ConversationProvider.Instagram.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Instagram.Reading;
using MultiMessengerAnalytics.ConversationProvider.MetaExport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram;

/// <summary>Turns the ZIP archive of an Instagram export, read as it arrives, into the provider's own models: one chat
/// in memory at a time, the media and every other section passed over unread.</summary>
public static class InstagramArchiveReader
{
    private const string Inbox = "inbox";

    // Chats from people the account never accepted: passed over unread.
    private const string MessageRequests = "message_requests";

    private static readonly ArchivePaths ChatPaths = new(Inbox, MessageRequests);

    public static async Task<ExportSummary> ReadAsync(
        Stream stream,
        IExportCorpusSink sink,
        IProgress<ExportReadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(sink);

        var pump = new Pump(new ZipStreamReader(stream), sink, progress, new MetaDiagnostics());
        return await pump.ReadAsync(cancellationToken).ConfigureAwait(false);
    }

    private sealed class Pump(
        ZipStreamReader archive, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, MetaDiagnostics diagnostics)
        : MetaArchivePump(archive, sink, progress, ChatPaths, ThreadFile.SharedMessageKeys, diagnostics)
    {
        private readonly MetaDiagnostics _diagnostics = diagnostics;
        private readonly InstagramChatAssembler _assembler = new(diagnostics, new AttachmentPlaceholders());
        private readonly MetaOwnerVotes _owner = new();

        private AccountProfile _profile = new(Name: null, Username: null);

        protected override async ValueTask TakeAsync(ZipStreamEntry entry, CancellationToken cancellationToken)
        {
            if (PersonalInformationFile.IsAt(entry.Name))
            {
                var profile = entry.OpenRead();
                await using (profile.ConfigureAwait(false))
                    _profile = await PersonalInformationFile.ReadAsync(profile, cancellationToken).ConfigureAwait(false);

                return;
            }

            switch (Classify(entry, out var file))
            {
                case ArchiveEntryKind.ChatJson:
                    await TakeChatFileAsync(entry, file, cancellationToken).ConfigureAwait(false);
                    break;

                case ArchiveEntryKind.ChatHtml:
                    TakeHtmlChatFile();
                    break;
            }
        }

        protected override bool IsOtherMessengersFolder(string? topFolder) => ExportOrigins.IsFacebookActivity(topFolder);

        protected override bool SkipsBox(string box) => string.Equals(box, MessageRequests, StringComparison.Ordinal);

        protected override async ValueTask ReadThreadAsync(MetaThread thread, CancellationToken cancellationToken)
        {
            if (MetaChatRoles.Of(thread, _diagnostics) is not { } roles)
                return;

            _owner.Observe(roles, thread.Participants);
            if (_assembler.Assemble(thread, roles) is { } chat)
                await WriteAsync(chat, thread.Title, cancellationToken).ConfigureAwait(false);
        }

        protected override ExportSummary Summary()
        {
            var (owner, isDerived) = Owner();
            return _diagnostics.Summary() with { Owner = owner, IsOwnerDerived = isDerived };
        }

        // The account's own name is the one that is not the partner in every chat with one person, or with no such chat
        // the one person every group has. The profile names the owner too, and comes first, but only a name the chats
        // use gives the owner's id; with no chat telling, it has to be a member of a group. Neither found, the owner is
        // asked among the groups' members.
        private (DtoUser? Owner, bool IsDerived) Owner()
        {
            if (_profile.Name is { } profileName
                && (string.Equals(profileName, _owner.Told, StringComparison.Ordinal) || (!_owner.IsTold && _owner.IsMemberOfAGroup(profileName))))
            {
                return (MetaPeople.UserOf(profileName) with { UserName = _profile.Username ?? string.Empty }, false);
            }

            return _owner.Derived is { } derived ? (MetaPeople.UserOf(derived), true) : (null, false);
        }
    }
}
