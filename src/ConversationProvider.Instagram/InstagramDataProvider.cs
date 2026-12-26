using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram;

/// <summary>Serves an imported Instagram export. A forward is a reel or a post sent on, with the account that published
/// it; a call and a group's event are told by Meta's English lines.</summary>
public sealed class InstagramDataProvider : FileImportDataProvider
{
    private const string SourceName = "An Instagram export";

    private static readonly ProviderProfile ExportProfile = new(
        SourceName,
        ProviderCapabilities.None,
        ProviderData.Forwards | ProviderData.ForwardSources | ProviderData.CallDurations | ProviderData.Reactions | ProviderData.Seconds
        | ProviderData.Calls | ProviderData.CallKinds | ProviderData.MemberEvents,
        [
            DtoMediaType.Photo,
            DtoMediaType.Video,
            DtoMediaType.VoiceMsg,
            DtoMediaType.Gif,
            DtoMediaType.Sticker,
            DtoMediaType.WebLink,
            DtoMediaType.Contact,
            DtoMediaType.Other,
            DtoMediaType.SharedReel,
            DtoMediaType.SharedPost,
            DtoMediaType.SharedStory,
        ],
        ConversationKinds.Private | ConversationKinds.Groups)
    {
        MessengerName = InstagramConversationProviderInfo.MessengerDisplayName,
        OwnChatName = MetaPeople.OwnChatName,
        OwnNotes = new Dictionary<ProviderData, string>
        {
            [ProviderData.Roster] =
                "An Instagram export lists the members of a group without their ranks; when someone joined and who added them is known only for those the history shows joining, so ranks and earlier joins are left out.",
            [ProviderData.Albums] = FileImportNotes.AlbumsAsOnePhoto(SourceName),
            [ProviderData.ForwardDates] =
                "In an Instagram export a forward is a reel or a post someone sent on. When it was first published is not known, so how old the forwards were is left out.",
        },
    };

    internal InstagramDataProvider(IConversationProviderCache cache, TimeProvider? clock = null)
        : base(cache, clock)
    {
    }

    public override ProviderProfile Profile => ExportProfile;

    protected override string OwnerlessName => InstagramConversationProviderInfo.Name;

    protected override Task<ExportSummary> ReadAsync(
        Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken) =>
        InstagramArchiveReader.ReadAsync(stream, sink, progress, cancellationToken);

    protected override FileImportSummary Describe(ExportSummary summary) => InstagramSummaryWording.Of(summary);
}
