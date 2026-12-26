using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalAggregatesMediaTabComponent : GlobalAggregatesTabBase
{
    [Inject]
    protected IGlobalSummaryStore SummaryStore { get; set; } = default!;

    private (GlobalAnalysisResult Result, DtoDialog[] Dialogs, DtoChat[] Chats)? _routesOf;

    /// <summary>Null while the summaries of both scopes load.</summary>
    protected ContentRoutesView? Routes { get; private set; }

    /// <summary>Null while the summaries of both scopes load.</summary>
    protected OwnerStickerPacksView? StickerPacks { get; private set; }

    protected bool TellsStickerPacks => Tells(SourceData.StickerPacks);

    protected static string WindowLabel => NumberFormat.Quantity((int)ContentRoutes.Window.TotalDays, "day");

    // A route often runs from a group to a private chat, and a person sends from the same packs everywhere, so both
    // scopes are read whichever is shown, and read again with a new chat list, which may rename a chat of either.
    protected override async Task OnParametersSetAsync()
    {
        var routesOf = (Result, AppState.Dialogs, AppState.Chats);
        if (_routesOf == routesOf)
            return;

        _routesOf = routesOf;
        Routes = null;
        StickerPacks = null;
        try
        {
            var privateChats = await SummaryStore.GetAll(DialogKind.Private).ConfigureAwait(true);
            var groups = await SummaryStore.GetAll(DialogKind.Group).ConfigureAwait(true);
            var ownerUserId = AppState.OwnerUserId;
            var listedNames = ListedChatNames.Of(AppState);
            var summaries = privateChats.Concat(groups)
                .Select(stored => listedNames.Renamed(stored.Summary))
                .ToList();
            (Routes, StickerPacks) = await Task.Run(() => (new ContentRoutesView(summaries, ownerUserId), new OwnerStickerPacksView(summaries)))
                .ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to read the summaries of both scopes for the Global media tab");
        }
    }

    protected static string PassedOnNote(ContentRoutesView routes) =>
        "Where the messages I forwarded came from, over my private chats and groups together." + (routes.OwnForwards is { } own
            ? $" My own earlier messages I sent on again are not in the table: {NumberFormat.Quantity(own.Forwards, "forward")} " +
              $"to {NumberFormat.Quantity(own.Chats, "chat")}, most to {own.TopChat.Name} ({NumberFormat.Integer(own.TopChatForwards)})."
            : string.Empty);

    protected static string AuthorRoutesNote(ContentRoutesView routes) => routes.AuthorRoutesCount > 0
        ? $" A forward of someone's own message is a route too, from my private chat with them to where I sent it, " +
          $"whenever I sent it: {NumberFormat.Quantity(routes.AuthorRoutesCount, "such route", "such routes")}."
        : string.Empty;

    protected static string ShownRoutesNote(ContentRoutesView routes) => routes.ShownNote is { } note ? " " + note : string.Empty;

    protected IReadOnlyList<AggregateMediaBucket> AllMediaBuckets =>
        GetOrCompute(nameof(AllMediaBuckets), () => GlobalAggregatesView.MediaBuckets(Result.All));

    protected bool HasMedia => AllMediaBuckets.Count > 0;

    protected IReadOnlyList<AggregateMediaBucket> MediaDonutBuckets =>
        GetOrCompute(nameof(MediaDonutBuckets), () => GlobalAggregatesView.MediaFileBuckets(Result.All));

    protected ComparisonTableModel MediaTable => GetOrCompute(nameof(MediaTable), () => ScopeTable(MediaRows));

    // Links come below the totals, which leave them out. Voice and video messages are rows of the voice card alone,
    // though the total counts them as the donut does.
    private IReadOnlyList<ScopeStatRow> MediaRows => GetOrCompute(nameof(MediaRows), BuildMediaRows);

    private IReadOnlyList<ScopeStatRow> BuildMediaRows()
    {
        var rows = MediaDonutBuckets
            .Where(bucket => !VoiceAndVideoTypes.Contains(bucket.Type))
            .Select(bucket => ScopeStatRow.Count(MediaTypeLabels.Plural(bucket.Type), scope => scope.CountOf(bucket.Type)))
            .ToList();
        rows.Add(ScopeStatRow.Count("Total media files", scope => scope.TotalMediaCount));
        if (TellsMediaDetails)
            rows.Add(new ScopeStatRow("Total media size", scope => scope.TotalMediaSize.ToString(),
                Sum: totals => totals.TotalMediaSize.Bytes, SumFormat: bytes => new ByteSize((long)Math.Round(bytes)).ToString()));
        if (AllMediaBuckets.Any(bucket => bucket.Type == MediaType.WebLink))
            rows.Add(ScopeStatRow.Count(MediaTypeLabels.LinksNotCountedAsMedia, scope => scope.LinksCount));
        return rows;
    }

    protected string? MediaTotalNote => MediaDonutBuckets.Any(bucket => VoiceAndVideoTypes.Contains(bucket.Type))
        ? $"Total media files also counts the {VoiceLabels.For(Result.MediaTypes).Messages.ToLowerInvariant()}, listed under “{CallsAndVoiceTitle}”."
        : null;

    protected ApexChartOptions<AggregateMediaBucket> MediaDonutOptions => GetOrCompute(nameof(MediaDonutOptions), () =>
        CreateCircularChartOptions<AggregateMediaBucket>(
            [.. MediaDonutBuckets.Select(bucket => MediaTypeColors.Of(bucket.Type))], donutTotalLabel: "Media files"));

    protected ComparisonTableModel CallsAndVoiceTable =>
        GetOrCompute(nameof(CallsAndVoiceTable), () => ScopeTable(CallsAndVoiceRows));

    private static readonly ScopeStatRow[] CallKindRows =
    [
        ScopeStatRow.Count("Audio calls", scope => scope.AudioCallsCount),
        ScopeStatRow.Count("Video calls", scope => scope.VideoCallsCount),
    ];

    // A provider that cannot tell audio from video calls counts every call as audio, so only the total is true.
    private static readonly ScopeStatRow UntypedCallsRow = ScopeStatRow.Count("Calls", scope => scope.AudioCallsCount + scope.VideoCallsCount);

    private static readonly ScopeStatRow[] AnsweredAndMissedRows =
    [
        ScopeStatRow.Count("Completed", scope => scope.CompletedCallsCount),
        ScopeStatRow.Count("Missed", scope => scope.MissedCallsCount),
    ];

    private static readonly ScopeStatRow DeclinedRow = ScopeStatRow.Count("Declined", scope => scope.DeclinedCallsCount);

    private static readonly ScopeStatRow CallTimeRow = new(
        "Call time",
        scope => scope.CallsDurationUnknown ? Placeholder.Missing : DurationFormat.FromSeconds(scope.CallsDurationSeconds),
        Sum: totals => totals.CallsDurationUnknown ? null : totals.CallsDurationSeconds, SumFormat: DurationFormat.FromSeconds);

    private IReadOnlyList<ScopeStatRow> CallRows =>
    [
        .. Tells(SourceData.CallKinds) ? CallKindRows : [UntypedCallsRow],
        .. AnsweredAndMissedRows,
        .. ShownIf(Tells(SourceData.DeclinedCalls), DeclinedRow),
        .. ShownIf(Tells(SourceData.CallDurations), CallTimeRow),
    ];

    private static readonly MediaType[] VoiceAndVideoTypes = [MediaType.VoiceMsg, MediaType.VideoMsg];

    private IReadOnlyList<ScopeStatRow> VoiceAndVideoRows =>
    [
        .. VoiceAndVideoTypes
            .Where(Result.MediaTypes.Contains)
            .Select(type => ScopeStatRow.Count(MediaTypeLabels.Plural(type), scope => scope.CountOf(type))),
        .. ShownIf(TellsMediaDetails, new ScopeStatRow(
            "Voice/video duration", scope => DurationFormat.FromSeconds(VoiceAndVideoSeconds(scope)),
            Sum: totals => VoiceAndVideoSeconds(totals), SumFormat: DurationFormat.FromSeconds)),
    ];

    private static long VoiceAndVideoSeconds(ChatSummaryTotals totals) => (long)totals.VoiceAndVideoMessagesDuration.TotalSeconds;

    private bool TellsMediaDetails => Tells(SourceData.MediaDetails);

    protected string? LeftOutNote =>
        MissingNote((CountsCalls ? SourceData.Calls | SourceData.CallKinds | SourceData.DeclinedCalls | SourceData.CallDurations : SourceData.None)
                    | SourceData.MediaDetails | SourceData.StickerPacks);

    private IReadOnlyList<ScopeStatRow> CallsAndVoiceRows => HasCalls ? [.. CallRows, .. VoiceAndVideoRows] : VoiceAndVideoRows;

    protected string CallsAndVoiceTitle => HasCalls ? "Calls & voice" : VoiceLabels.For(Result.MediaTypes).Card;

    protected const string CallSidesNote =
        "A call counts on the side of who started it: “Missed” under Me are my calls the partner missed.";
}
