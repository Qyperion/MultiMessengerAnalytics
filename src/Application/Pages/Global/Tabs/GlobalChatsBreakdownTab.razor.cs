using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalChatsBreakdownTabComponent : GlobalTabBase
{
    protected GlobalChatsView View => GetOrCompute(nameof(View), () => new GlobalChatsView(Result, Presentation.ChatNames));

    protected const int PeoplePerPage = ChatTableOrder.PageSize;

    private SourceData KnownData => Result.KnownData;

    protected IReadOnlyList<ChatRankMetric> RankMetrics => GlobalChatsView.RankMetricsFor(IsGroup, KnownData);
    protected string SelectedMetricKey { get; set; } = GlobalChatsView.DefaultRankMetricKey;

    protected ChatRankMetric SelectedMetric => GlobalChatsView.RankMetricFor(SelectedMetricKey, IsGroup, KnownData);

    protected GroupBreakdown MetricBreakdown =>
        Presentation.BuildChatBreakdown(
            SelectedMetric.Key, SelectedMetric.Metric, SelectedMetric.Columns, TopChats, SelectedMetric.SkipsFlooredChats);

    /// <summary>Of all the messages: the chats past it, or past the bars a chart can name, are stacked into the last bar.</summary>
    public const double ParetoKeptShare = 95;

    /// <summary>Every chat with messages; past the bars a chart can name, the tail is one bar.</summary>
    protected Pareto AttentionPareto => GetOrCompute(nameof(AttentionPareto), () => Pareto
        .Of(Presentation.RankedChats.Select(row => new ParetoItem(
            Presentation.ChatNames.Of(row), row.Summary.All.MessagesCount, Presentation.ColorFor(row))))
        .FoldTail(ParetoKeptShare, MaxSlantedLabels, GroupPresentationContext.OthersLabel, UserColorsPalette.Others));

    protected string MajorityLabel => AttentionPareto.MajorityLabel("chat", "holds", "hold");

    protected string ParetoCaption =>
        Pareto.Reading("chat", IsGroup ? "the messages of my groups" : "my messaging")
        + (AttentionPareto.NamedShare is { } namedShare
            ? $" The chats past {NumberFormat.PercentValue(namedShare)} of the messages are stacked into the last bar."
            : string.Empty);

    protected string GiniText => NumberFormat.Decimal2(Result.AttentionGini);

    private (GlobalAnalysisResult Result, DtoDialog[] Dialogs, string? OwnerUserId, SharedGroupPeopleView View)? _groupPeople;

    /// <summary>Cached per chat list as well: a page opened by its address renders before the circuit has the list, whose
    /// private chats then bring their names and links.</summary>
    protected SharedGroupPeopleView GroupPeople
    {
        get
        {
            var dialogs = AppState.Dialogs;
            var ownerUserId = AppState.OwnerUserId;
            if (_groupPeople is { } built && ReferenceEquals(built.Result, Result) && ReferenceEquals(built.Dialogs, dialogs)
                && built.OwnerUserId == ownerUserId)
                return built.View;

            var view = new SharedGroupPeopleView(Result, Presentation.ChatNames, ownerUserId, PrivateChatNames(dialogs));
            _groupPeople = (Result, dialogs, ownerUserId, view);
            return view;
        }
    }

    private static Dictionary<string, string> PrivateChatNames(DtoDialog[] dialogs)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var dialog in dialogs)
        {
            if (dialog.Id?.Id is { Length: > 0 } id && dialog.Recipient is { } recipient)
                names.TryAdd(id, recipient.FullName is { Length: > 0 } name ? name : id);
        }
        return names;
    }

    protected bool HasGroupPeople => IsGroup && GroupPeople.People.Count > 0;
    protected bool HasGroupPairs => IsGroup && GroupPeople.Pairs.Count > 0;

    protected string GroupPeopleNote =>
        $"{NumberFormat.Quantity(GroupPeople.People.Count, "person", "people")} besides me wrote in at least " +
        $"{NumberFormat.Integer(StatisticsConstants.SharedPeople.MinGroups)} of these groups, told apart by their account, not by name; a " +
        $"group keeps its {NumberFormat.Integer(StatisticsConstants.Global.MaxSummaryAuthors)} busiest authors. The last column opens our private chat where the chat list has one.";

    protected string GroupGraphNote =>
        $"A circle is a person besides me who wrote in at least {NumberFormat.InWords(StatisticsConstants.SharedPeople.MinGroups)} of these groups, a square a group they wrote in, and a " +
        "line joins a person to each of their groups, so people who meet in the same groups sit together. Every group and " +
        "the most linked people are named where the name fits; hover for the rest, and a click opens the group or our private chat." +
        (GroupPeople.GraphIsCut
            ? $" The {NumberFormat.Integer(SharedGroupPeopleView.MaxGraphPeople)} people with the most groups are drawn."
            : string.Empty);

    protected const string OverlapHint =
        "The people the two groups share, out of the people who wrote in either of them, me left out (the Jaccard index).";

    protected string GroupPairsNote =>
        $"The pairs of groups with at least {NumberFormat.Quantity(StatisticsConstants.SharedPeople.MinSharedPeople, "shared person", "shared people")}, " +
        "the most shared people first.";
}
