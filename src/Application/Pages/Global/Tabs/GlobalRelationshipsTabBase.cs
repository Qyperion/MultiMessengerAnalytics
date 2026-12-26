using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public abstract class GlobalRelationshipsTabBase : GlobalTabBase
{
    protected GlobalRelationshipsView View =>
        GetOrCompute(nameof(View), () => new GlobalRelationshipsView(Result, Scope, _nonHumanChatKeys));

    private IReadOnlySet<string> _nonHumanChatKeys = new HashSet<string>();

    // A list refresh can bring a new bot under an unchanged Result, and the leagues are memoized per Result.
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        var nonHumanChatKeys = NonHumanChatKeys;
        if (_nonHumanChatKeys.SetEquals(nonHumanChatKeys))
            return;

        _nonHumanChatKeys = nonHumanChatKeys;
        DropDerivedValues();
    }

    protected string LeaguesLeftOutNote => string.Join(' ', new[] { LeagueFloorNote, UnrankedChatsNote }.OfType<string>());

    private string? LeagueFloorNote => View.LeagueFloor > 0
        ? $"Chats under {NumberFormat.Quantity(View.LeagueFloor, "message")} are left out."
        : null;

    protected string? UnrankedChatsNote => View.HasNonHumanChats ? $"{NonHumanChats.InWords} are not ranked." : null;

    protected const int PageSize = StatisticsDisplayConstants.Tables.PageSize;

    protected GroupBreakdown LeagueBreakdown(ChatLeague league) =>
        Presentation.BuildChatBreakdown(league.Key, league.Metric, league.Columns, TopChats);
}
