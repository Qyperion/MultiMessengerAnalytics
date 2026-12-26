using AntDesign;

using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class KillerReviverTabComponent : SessionTabBase
{
    [CascadingParameter(Name = CascadeNames.HighlightedMemberId)]
    public string? HighlightedMemberId { get; set; }

    protected const string NetReviverTitle = "Net reviver score (R − K)";

    protected ConversationFlowStatistics ConversationFlow => Statistics.ConversationFlow;

    protected IReadOnlyList<ConversationRoleViewModel> ConversationRoleViewModels =>
        GetOrCompute(nameof(ConversationRoleViewModels), GetConversationRoleViewModels);

    protected string FirstStarterName => ResolveUserName(ConversationFlow.FirstStarterUserId);
    protected string LastCloserName => ResolveUserName(ConversationFlow.LastCloserUserId);

    protected string SankeyReading =>
        $"Reading: on the left, who sent the last message before a pause of {ThresholdFormat.Duration(SessionStatistics.PauseThreshold)}; " +
        "on the right, who wrote first after it. A band's width is how often that hand-over happened.";

    protected ConversationFlowView FlowView
    {
        get => CardView(ConversationFlowView.Bar);
        set => KeepCardView(value);
    }

    protected ApexChartOptions<ConversationRoleViewModel> KillerReviverChartOptions =>
        GetOrCompute(nameof(KillerReviverChartOptions), () => CreateKillerReviverChartOptions(
            ParticipantNoun, ConversationRoleChartViewModels));

    /// <summary>A reviver opens and a killer closes, so they wear Day starters' opened and closed colors.</summary>
    private static ApexChartOptions<ConversationRoleViewModel> CreateKillerReviverChartOptions(
        string participantNoun, IReadOnlyList<ConversationRoleViewModel> roles)
    {
        var options = CreateGroupedBarOptions<ConversationRoleViewModel>(
            [SeriesColorsPalette.SecondCategory, SeriesColorsPalette.FirstCategory],
            nameAxisTitle: participantNoun,
            valueAxisTitle: "Count");
        UseWholeNumberTicks(options, roles.SelectMany(role => new double[] { role.KillerCount, role.ReviverCount }));
        return FitNameAxis(options, roles.Select(role => role.Username));
    }

    protected IReadOnlyList<ConversationRoleViewModel> ConversationRoleChartViewModels =>
        GetOrCompute(nameof(ConversationRoleChartViewModels), () => IsGroup
            ? GroupPresentationContext.SplitTopK(
                [.. ConversationRoleViewModels.OrderByDescending(role => role.ReviverCount + role.KillerCount)], TopK).Top
            : ConversationRoleViewModels);

    protected string ShownMembersText =>
        ChartedMembers.Of(ConversationRoleChartViewModels.Count, ConversationRoleViewModels.Count) is { AreEveryone: true } everyone
            ? $"The bar and the table show {everyone.InSentence}."
            : $"The bar shows the {NumberFormat.Integer(ConversationRoleChartViewModels.Count)} members who closed or reopened a session most often; the table lists everyone.";

    /// <summary>The members of the bar the Sankey swaps with; a group's rest of a side is one node.</summary>
    protected IReadOnlyList<string> SankeyMemberIds =>
        GetOrCompute(nameof(SankeyMemberIds), () =>
            (IReadOnlyList<string>)[.. InMemberOrder(ConversationRoleChartViewModels, role => role.UserId).Select(role => role.UserId)]);

    /// <summary>ApexCharts would size it by the card's width; never shorter than the Sankey it swaps with.</summary>
    protected int KillerReviverChartHeight => RowChartHeight(
        ConversationRoleChartViewModels.Count, KillerReviverChromePx, KillerReviverRowPitchPx, ConversationSankeyComponent.ChartHeightPx);

    private const int KillerReviverRowPitchPx = 36;

    private const int KillerReviverChromePx = 110;

    protected static readonly SortDirection[] DescendingFirst = [SortDirection.Descending, SortDirection.Ascending, SortDirection.None];

    /// <summary>Ranked by the net score, as the domain orders them.</summary>
    private List<ConversationRoleViewModel> GetConversationRoleViewModels()
    {
        return ConversationFlow.UsersResults
            .Select((r, index) => new ConversationRoleViewModel
            {
                Rank = index + 1,
                UserId = r.UserId,
                Username = MemberDisplayName.OfResult(r.Username, r.UserId),
                KillerCount = r.KillerCount,
                ReviverCount = r.ReviverCount,
                NetReviverScore = r.NetReviverScore
            })
            .ToList();
    }
}

public enum ConversationFlowView
{
    Bar,
    Sankey,
}

public class ConversationRoleViewModel
{
    public int Rank { get; set; }
    public required string UserId { get; set; }
    public required string Username { get; set; }
    public int KillerCount { get; set; }
    public int ReviverCount { get; set; }
    public int NetReviverScore { get; set; }
}
