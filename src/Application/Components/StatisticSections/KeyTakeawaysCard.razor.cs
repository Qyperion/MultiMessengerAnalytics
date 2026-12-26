using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Takeaways;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Components.StatisticSections;

public class KeyTakeawaysCardComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<TakeawaySentence> Takeaways { get; set; } = [];

    [Parameter, EditorRequired]
    public IReadOnlyDictionary<string, string> MemberColors { get; set; } = new Dictionary<string, string>();

    /// <summary>Null outside a conversation's statistics page: no takeaway gets a link then.</summary>
    [CascadingParameter(Name = CascadeNames.StatTabLinks)]
    public StatTabLinks? TabLinks { get; set; }

    protected string MemberColor(SentenceFragment fragment) => UserColorsPalette.MemberColor(MemberColors, fragment.SubjectKey);

    protected StatTabLink? EvidenceOf(Takeaway takeaway)
    {
        var (tabKey, subTabKey) = EvidenceTabOf(takeaway);
        return TabLinks?.To(tabKey, subTabKey);
    }

    public static (string TabKey, string SubTabKey) EvidenceTabOf(Takeaway takeaway) => takeaway switch
    {
        VolumeTakeaway => (DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.BalanceTabKey),
        ConversationTakeaway => (DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.KillerReviverTabKey),
        RhythmTakeaway => (DialogStatTabKeys.TimeTabKey, DialogStatTabKeys.DateStatisticsTabKey),
        YearChangeTakeaway => (DialogStatTabKeys.TrendsTabKey, DialogStatTabKeys.YearOverYearTabKey),
        GroupVolumeTakeaway => (DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.BalanceTabKey),
        GroupResponseTakeaway => (DialogStatTabKeys.InfluenceTabKey, DialogStatTabKeys.InfluenceRankingTabKey),
        GroupRhythmTakeaway => (DialogStatTabKeys.TimeTabKey, DialogStatTabKeys.DateStatisticsTabKey),
        _ => throw new ArgumentOutOfRangeException(nameof(takeaway), takeaway.GetType().Name, "No evidence tab for this takeaway."),
    };

    public static Icon IconOf(Takeaway takeaway) => takeaway switch
    {
        VolumeTakeaway => Fas.BalanceScale,
        ConversationTakeaway => Fas.Comments,
        RhythmTakeaway or GroupRhythmTakeaway => Fas.Clock,
        GroupVolumeTakeaway => Fas.Users,
        GroupResponseTakeaway => Fas.Reply,
        YearChangeTakeaway { Degree: DifferenceDegree.Negligible } => Fas.CalendarAlt,
        YearChangeTakeaway { IsBusier: true } => Fas.ArrowTrendUp,
        YearChangeTakeaway => Fas.ArrowTrendDown,
        _ => throw new ArgumentOutOfRangeException(nameof(takeaway), takeaway.GetType().Name, "No icon for this takeaway."),
    };
}
