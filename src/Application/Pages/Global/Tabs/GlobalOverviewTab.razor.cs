using ApexCharts;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalOverviewTabComponent : GlobalTabBase
{
    protected sealed record KpiCardModel(string Title, string Value, Icon Icon);

    // Public so ApexChart's TItem resolves in the generated Razor class.
    public sealed record SideSlice(string Name, double Value);

    protected IReadOnlyList<KpiCardModel> Kpis => GetOrCompute(nameof(Kpis), BuildKpis);

    private IReadOnlyList<KpiCardModel> BuildKpis()
    {
        var all = Result.All;
        var me = Result.Me;
        int sidesMessages = me.MessagesCount + Result.Partners.MessagesCount;
        double myShare = sidesMessages > 0 ? 100.0 * me.MessagesCount / sidesMessages : 0;

        List<KpiCardModel> kpis =
        [
            new("Chats analyzed", NumberFormat.Integer(Result.ChatRows.Count), Fas.Comments),
            new("Total messages", NumberFormat.Integer(all.MessagesCount), Fas.EnvelopeOpenText),
            new("My messages", $"{NumberFormat.Integer(me.MessagesCount)} · {NumberFormat.PercentValue(myShare)}", Fas.User),
            new("Words", NumberFormat.Integer(all.WordsCount), Fas.FileWord),
            new("Characters", NumberFormat.Integer(all.CharsCount), Fas.TextHeight),
            new("Media files", NumberFormat.Integer(all.TotalMediaCount), Fas.PhotoVideo),
        ];

        if (HasCalls && Tells(SourceData.CallDurations))
            kpis.Add(new("Call time", all.CallsDurationUnknown ? Placeholder.Missing : DurationFormat.FromSeconds(all.CallsDurationSeconds), Fas.Phone));

        if (Tells(SourceData.MediaDetails))
            kpis.Add(new("Voice/video duration", DurationFormat.FromSeconds((long)all.VoiceAndVideoMessagesDuration.TotalSeconds), Fas.Microphone));

        kpis.AddRange(
        [
            new("Talking since", Result.CorpusStart is { } start ? DayLabel(start) : Placeholder.Missing, Fas.CalendarDay),
            new("Active days", NumberFormat.Integer(all.MessagesPerDay.Count), Fas.CalendarWeek),
            new("Current streak", StreakLabel, Fas.Fire),
        ]);
        return kpis;
    }

    protected string? LeftOutNote => MissingNote(
        SourceData.Edits | SourceData.Forwards | SourceData.MediaDetails | SourceData.Reactions
        | (CountsCalls ? SourceData.Calls | SourceData.CallDurations : SourceData.None));

    protected GlobalMeVsPartnersView MeVsPartners => GetOrCompute(nameof(MeVsPartners),
        () => new GlobalMeVsPartnersView(Result, Scope, AppState.StatisticsSettings.ToConfiguration()));

    private string StreakLabel => Result.CurrentMergedStreak is { Days: > 0 } streak
        ? NumberFormat.Quantity(streak.Days, "day")
        : Placeholder.Missing;

    protected ChatTiles MessagesByChat => GetOrCompute(nameof(MessagesByChat), () => ChatTiles.Of(
        Presentation.RankedChats.Select(row =>
            (row.Summary.DialogId, Presentation.ChatNames.Of(row), row.Summary.All.MessagesCount)),
        TreemapPalette.Tile));

    protected IReadOnlyList<SideSlice> MeVsPartnersSlices => GetOrCompute(nameof(MeVsPartnersSlices), () =>
        (IReadOnlyList<SideSlice>)
        [
            new(GlobalScopeNames.Me, Result.Me.MessagesCount),
            new(GlobalScopeNames.Others(Scope), Result.Partners.MessagesCount),
        ]);

    protected readonly ApexChartOptions<SideSlice> MeVsPartnersOptions =
        CreateCircularChartOptions<SideSlice>(colors: UserColorsPalette.ChartColorsUsersOnly);
}
