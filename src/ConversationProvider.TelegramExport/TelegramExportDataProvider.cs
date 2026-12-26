using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport;

/// <summary>Serves an imported Telegram Desktop export. Beyond what any file lacks, an export has no member list of a
/// group other than those who wrote.</summary>
public sealed class TelegramExportDataProvider : FileImportDataProvider
{
    /// <summary>The account that sends sign-in codes and service notifications; the export keeps its chat under
    /// Telegram's own id.</summary>
    private const string ServiceNotificationsAccountId = "777000";

    private const string ExportName = "Telegram Desktop export";
    private const string SourceName = "A " + ExportName;

    // Of a thrown die the export keeps an empty message.
    private static readonly IReadOnlySet<DtoMediaType> MediaTypes = ProviderMediaTypes.Attachments.Where(type => type != DtoMediaType.Dice).ToHashSet();

    private static readonly ProviderProfile ExportProfile = new(
        SourceName,
        ProviderCapabilities.None,
        ProviderData.ReplyLinks | ProviderData.Edits | ProviderData.EditDates | ProviderData.Forwards | ProviderData.ForwardSources | ProviderData.TextEntities
        | ProviderData.MemberEvents | ProviderData.MediaDetails | ProviderData.DeclinedCalls
        | ProviderData.CallDurations | ProviderData.Reactions | ProviderData.Seconds | ProviderData.Calls | ProviderData.InlineBots
        | ProviderData.Polls | ProviderData.Formatting,
        MediaTypes,
        ConversationKinds.Private | ConversationKinds.Bots | ConversationKinds.Groups | ConversationKinds.Channels)
    {
        MessengerName = TelegramExportConversationProviderInfo.MessengerDisplayName,
        ServiceAccountIds = new HashSet<string> { ServiceNotificationsAccountId },
        CustomReactionEmoji = "Telegram premium/custom emoji",
        UnattributedReactions = $"a {ExportName} names only some of those who reacted",
        OwnNotes = new Dictionary<ProviderData, string>
        {
            [ProviderData.ExactEdits] =
                $"{SourceName} moves a message's edit time when someone reacts to it, so an edit of a " +
                "message with reactions counts only when it came after the last reaction: the numbers are a lower bound.",
        },
    };

    internal TelegramExportDataProvider(IConversationProviderCache cache, TimeProvider? clock = null)
        : base(cache, clock)
    {
    }

    public override ProviderProfile Profile => ExportProfile;

    protected override string OwnerlessName => TelegramExportConversationProviderInfo.Name;

    protected override Task<ExportSummary> ReadAsync(
        Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken) =>
        TelegramExportReader.ReadAsync(stream, sink, progress, cancellationToken);

    protected override FileImportSummary Describe(ExportSummary summary) => TelegramExportSummaryWording.Of(summary);
}
