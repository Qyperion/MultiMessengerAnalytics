using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger;

/// <summary>Serves the chats of a Messenger account imported from its two archives.</summary>
public sealed class MessengerDataProvider : FileImportDataProvider
{
    private const string SourceName = "A Messenger export";

    private static readonly ProviderProfile ExportProfile = new(
        SourceName,
        ProviderCapabilities.None,
        ProviderData.CallDurations | ProviderData.Reactions | ProviderData.Seconds | ProviderData.Calls,
        [
            DtoMediaType.Photo,
            DtoMediaType.Video,
            DtoMediaType.VoiceMsg,
            DtoMediaType.Gif,
            DtoMediaType.Sticker,
            DtoMediaType.File,
            DtoMediaType.WebLink,
            DtoMediaType.Geo,
            DtoMediaType.Other,
        ],
        ConversationKinds.Private | ConversationKinds.Groups)
    {
        MessengerName = MessengerConversationProviderInfo.MessengerDisplayName,
        OwnChatName = MetaPeople.OwnChatName,
        OwnNotes = new Dictionary<ProviderData, string>
        {
            [ProviderData.Roster] =
                "A Messenger export lists the members of a group, but not when they joined, who invited them or their ranks, so those are left out.",
            [ProviderData.CallKinds] =
                "A Messenger export gives the length of a call but not whether it was audio or video, so the split between them is left out.",
            [ProviderData.Albums] = FileImportNotes.AlbumsAsOnePhoto(SourceName),
        },
    };

    internal MessengerDataProvider(IConversationProviderCache cache, TimeProvider? clock = null)
        : base(cache, clock)
    {
    }

    public override ProviderProfile Profile => ExportProfile;

    protected override string OwnerlessName => MessengerConversationProviderInfo.Name;

    protected override Task<ExportSummary> ReadAsync(
        Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken) =>
        MessengerArchiveReader.ReadAsync(stream, sink, progress, cancellationToken);

    protected override FileImportSummary Describe(ExportSummary summary) => MessengerSummaryWording.Of(summary);
}
