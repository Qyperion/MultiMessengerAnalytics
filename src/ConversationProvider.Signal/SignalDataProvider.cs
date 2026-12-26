using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

namespace MultiMessengerAnalytics.ConversationProvider.Signal;

/// <summary>Serves the chats of a Signal account imported from its export of chat history. The file always names its
/// account, so the user is never asked which author they are.</summary>
public sealed class SignalDataProvider : FileImportDataProvider
{
    private const string SourceName = "A Signal export";

    private static readonly ProviderProfile ExportProfile = new(
        SourceName,
        ProviderCapabilities.None,
        ProviderData.Roster | ProviderData.ReplyLinks | ProviderData.Edits | ProviderData.EditDates | ProviderData.ExactEdits | ProviderData.MemberEvents
        | ProviderData.MediaDetails | ProviderData.CallKinds | ProviderData.DeclinedCalls | ProviderData.PeopleContacts
        | ProviderData.Reactions | ProviderData.Seconds | ProviderData.Calls | ProviderData.StickerPacks | ProviderData.Formatting,
        [
            DtoMediaType.Photo,
            DtoMediaType.Video,
            DtoMediaType.Audio,
            DtoMediaType.VoiceMsg,
            DtoMediaType.Gif,
            DtoMediaType.Sticker,
            DtoMediaType.File,
            DtoMediaType.WebLink,
            DtoMediaType.Contact,
            DtoMediaType.Poll,
            DtoMediaType.Other,
        ],
        ConversationKinds.Private | ConversationKinds.Groups)
    {
        MessengerName = SignalConversationProviderInfo.MessengerDisplayName,
        OwnChatName = SignalChats.OwnChatName,
        OwnNotes = new Dictionary<ProviderData, string>
        {
            [ProviderData.Albums] = FileImportNotes.AlbumsAsOnePhoto(SourceName),
            [ProviderData.Forwards] =
                "Signal does not mark a forwarded message as forwarded, so forwards are left out.",
        },
    };

    internal SignalDataProvider(IConversationProviderCache cache, TimeProvider? clock = null)
        : base(cache, clock)
    {
    }

    public override ProviderProfile Profile => ExportProfile;

    protected override string OwnerlessName => SignalConversationProviderInfo.Name;

    protected override async Task<ExportSummary> ReadAsync(
        Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken)
    {
        var text = await SignalFileStart.RequireTextAsync(stream, cancellationToken).ConfigureAwait(false);
        return await SignalExportReader.ReadAsync(text, sink, progress, cancellationToken).ConfigureAwait(false);
    }

    protected override FileImportSummary Describe(ExportSummary summary) => SignalSummaryWording.Of(summary);
}
