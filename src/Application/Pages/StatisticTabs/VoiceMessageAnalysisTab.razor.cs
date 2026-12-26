using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class VoiceMessageAnalysisTabComponent : StatisticsTabBase
{
    protected TableStatItem[] TableStats { get; set; } = [];

    protected VoiceMessageAnalysis AllVoice => AllUsersStatistics.VoiceMessageAnalysis;

    protected const string VoiceColor = SeriesColorsPalette.FirstCategory;
    protected const string VideoColor = SeriesColorsPalette.SecondCategory;

    protected bool TellsMediaDetails => Tells(SourceData.MediaDetails);

    protected string? MediaDetailsNote => MissingNote(SourceData.MediaDetails);

    protected bool HasDurationData => TellsMediaDetails && AllVoice.DurationCoveragePercentage > 0;

    protected bool ShowsNoDurations => TellsMediaDetails && !HasDurationData && AllVoice.TotalVoiceAndVideoMessagesCount > 0;

    protected bool HasVoiceOrVideoMessages => AllVoice.TotalVoiceAndVideoMessagesCount > 0;

    protected string NoVoiceOrVideoText => VoiceLabels.NoneIn(InChatOrPeriod);

    protected bool ShowVoice => MediaTypes.Contains(MediaType.VoiceMsg) && AllVoice.VoiceMessagesCount > 0;

    protected bool ShowVideo => MediaTypes.Contains(MediaType.VideoMsg) && AllVoice.VideoMessagesCount > 0;

    protected bool ShowBothKinds => ShowVoice && ShowVideo;

    protected bool ShowVoiceSize => ShowVoice && TellsMediaDetails;

    protected bool ShowVideoSize => ShowVideo && TellsMediaDetails;

    // Both kinds fill a row with four count and size tiles, so the three durations take a row of their own.
    protected bool DurationsInOwnGrid => ShowBothKinds && HasDurationData;

    private string DurationTitle => ShowBothKinds ? "Voice/video duration" : ShowVoice ? "Voice duration" : "Video duration";

    protected const string NoDurationsText =
        "No durations: these voice and video messages carry none, which exported chats don't keep.";

    /// <summary>Null while every length is known, or none is.</summary>
    protected double? PartialDurationCoverage =>
        HasDurationData && AllVoice.DurationCoveragePercentage is { } coverage and < 100 ? coverage : null;

    protected const string DurationCoverageCaption = "Durations count only messages with a known length";

    protected string DurationCoverageHint => HintOf(MetricKey.DurationCoverage);

    private static string DurationOrDash(TimeSpan span) =>
        span > TimeSpan.Zero ? FormatRoundedDuration(span) : Placeholder.Missing;

    private static double? SecondsOrNull(TimeSpan span) => span > TimeSpan.Zero ? span.TotalSeconds : null;

    private static TableStatItem AverageSizeStat(string name, Func<VoiceMessageAnalysis, ByteSize?> size) =>
        TableStatItem.Measure(name, user => size(user.VoiceMessageAnalysis)?.Bytes, bytes => new ByteSize((long)bytes).ToString());

    private const string ShareOfMessages = "Share of messages";

    protected GroupBreakdown VoiceBreakdown => BuildBreakdown(
        nameof(VoiceBreakdown),
        rankMetric: user => user.VoiceMessageAnalysis.TotalVoiceAndVideoMessagesCount,
        columns:
        [
            BreakdownColumn.Sum("Voice messages", u => u.VoiceMessageAnalysis.VoiceMessagesCount, blankWhenZero: true),
            BreakdownColumn.Sum("Video messages (circles)", u => u.VoiceMessageAnalysis.VideoMessagesCount, blankWhenZero: true),
            .. ShownIf(ShowBothKinds,
                BreakdownColumn.Sum("Total", u => u.VoiceMessageAnalysis.TotalVoiceAndVideoMessagesCount)),
            .. ShownIf(TellsMediaDetails,
                new BreakdownColumn(DurationTitle, m => DurationOrDash(TimeSpan.FromSeconds(m.Sum(u => u.VoiceMessageAnalysis.TotalDuration.TotalSeconds))),
                    SortValue: u => SecondsOrNull(u.VoiceMessageAnalysis.TotalDuration))),
            BreakdownColumn.PerMember(ShareOfMessages, u => u.VoiceMessageAnalysis.VoiceAndVideoPercentage, NumberFormat.PercentValue),
            .. ShownIf(TellsMediaDetails,
                new BreakdownColumn("Voice size", m => new ByteSize(m.Sum(u => u.VoiceMessageAnalysis.VoiceMessagesTotalSize.Bytes)).ToString(),
                    IsBlank: u => u.VoiceMessageAnalysis.VoiceMessagesTotalSize.Bytes == 0,
                    SortValue: u => u.VoiceMessageAnalysis.VoiceMessagesTotalSize.Bytes)),
        ]);

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        TableStats =
        [
            .. ShownIf(ShowVoice, CountStat("Voice messages", u => u.VoiceMessageAnalysis.VoiceMessagesCount)),
            .. ShownIf(ShowVideo, CountStat("Video messages (circles)", u => u.VoiceMessageAnalysis.VideoMessagesCount)),
            .. ShownIf(ShowBothKinds, CountStat("Total voice & video", u => u.VoiceMessageAnalysis.TotalVoiceAndVideoMessagesCount)),
            Stat(ShareOfMessages, u => NumberFormat.PercentValue(u.VoiceMessageAnalysis.VoiceAndVideoPercentage),
                magnitude: u => u.VoiceMessageAnalysis.VoiceAndVideoPercentage),
            .. ShownIf(ShowVoice && TellsMediaDetails,
                Stat("Voice duration", u => DurationOrDash(u.VoiceMessageAnalysis.VoiceMessagesTotalDuration),
                    magnitude: u => SecondsOrNull(u.VoiceMessageAnalysis.VoiceMessagesTotalDuration), isDuration: true),
                Stat("Average voice duration", u => DurationOrDash(u.VoiceMessageAnalysis.AverageVoiceMessageDuration),
                    magnitude: u => SecondsOrNull(u.VoiceMessageAnalysis.AverageVoiceMessageDuration), isDuration: true)),
            .. ShownIf(ShowVideo && TellsMediaDetails,
                Stat("Video duration", u => DurationOrDash(u.VoiceMessageAnalysis.VideoMessagesTotalDuration),
                    magnitude: u => SecondsOrNull(u.VoiceMessageAnalysis.VideoMessagesTotalDuration), isDuration: true),
                Stat("Average video duration", u => DurationOrDash(u.VoiceMessageAnalysis.AverageVideoMessageDuration),
                    magnitude: u => SecondsOrNull(u.VoiceMessageAnalysis.AverageVideoMessageDuration), isDuration: true)),
            .. ShownIf(TellsMediaDetails,
                TableStatItem.Measure("Duration coverage", u => u.VoiceMessageAnalysis.DurationCoveragePercentage, NumberFormat.PercentValue,
                    DurationCoverageHint)),
            .. ShownIf(ShowVoiceSize,
                Stat("Voice messages size", u => u.VoiceMessageAnalysis.VoiceMessagesTotalSize.ToString(),
                    magnitude: u => u.VoiceMessageAnalysis.VoiceMessagesTotalSize.Bytes)),
            .. ShownIf(ShowVideoSize,
                Stat("Video messages size", u => u.VoiceMessageAnalysis.VideoMessagesTotalSize.ToString(),
                    magnitude: u => u.VoiceMessageAnalysis.VideoMessagesTotalSize.Bytes)),
            .. ShownIf(ShowVoiceSize, AverageSizeStat("Average voice size", voice => voice.AverageVoiceMessageSize)),
            .. ShownIf(ShowVideoSize, AverageSizeStat("Average video size", voice => voice.AverageVideoMessageSize)),
        ];
    }
}
