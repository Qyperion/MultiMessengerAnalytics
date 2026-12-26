using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp;

/// <summary>Serves WhatsApp chats imported from "Export chat", a file at a time or several at once. Each file is one
/// chat: it adds that chat, or takes the place of the chat of the same name and kind within its own span of time — an
/// export may hold only the newest messages, so what is kept from before the file's first message and after its last
/// stays — and leaves the others. The session's owner, as the earlier files told it, goes to the reader, which writes
/// the owner's messages under one id whatever name a file calls them by.</summary>
public sealed class WhatsAppDataProvider : FileImportDataProvider
{
    private static readonly ProviderProfile ExportProfile = new(
        "A WhatsApp chat export",
        ProviderCapabilities.None,
        WhatsAppChatData.AtMost,
        [
            DtoMediaType.Photo,
            DtoMediaType.Video,
            DtoMediaType.Audio,
            DtoMediaType.VoiceMsg,
            DtoMediaType.Gif,
            DtoMediaType.Sticker,
            DtoMediaType.File,
            DtoMediaType.Contact,
            DtoMediaType.Poll,
            DtoMediaType.Geo,
            DtoMediaType.Other,
        ],
        ConversationKinds.Private | ConversationKinds.Groups)
    {
        MessengerName = WhatsAppConversationProviderInfo.MessengerDisplayName,
        OwnChatName = OwnChat,
    };

    internal const string OwnChat = "Message yourself";

    internal WhatsAppDataProvider(IConversationProviderCache cache, TimeProvider? clock = null)
        : base(cache, clock)
    {
    }

    public override ProviderProfile Profile => ExportProfile;

    protected override string OwnerlessName => WhatsAppConversationProviderInfo.Name;

    // The owner is null until a file told it: of such a group the user is asked which author is theirs.
    protected override Task<ExportSummary> ReadAsync(
        Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken) =>
        WhatsAppExportReader.ReadAsync(stream, file, sink, progress, cancellationToken);

    protected override FileImportSummary Describe(ExportSummary summary) => WhatsAppSummaryWording.Of(summary);

    protected override ExportZoneChange ZoneChange => WhatsAppZoneChange.Apply;
}
