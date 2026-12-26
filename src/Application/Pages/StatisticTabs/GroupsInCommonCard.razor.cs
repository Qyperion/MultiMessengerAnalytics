using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>The owner's groups the partner of a private chat wrote in, from the persisted Global summaries of the
/// groups, so it shows only after a Global run over them.</summary>
public class GroupsInCommonCardComponent : ComponentBase
{
    public sealed record GroupInCommonRow(
        string DialogId, string Name, int TheirMessagesCount, int MyMessagesCount, int AllMessagesCount, DateTime LastMessageDate);

    [Inject]
    protected IGlobalSummaryStore SummaryStore { get; set; } = default!;

    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    /// <summary>The partner's account id, which is the private chat's own id.</summary>
    [Parameter, EditorRequired] public string PersonId { get; set; } = string.Empty;

    protected const int RowsPerPage = StatisticsDisplayConstants.Tables.PageSize;

    protected IReadOnlyList<GroupInCommonRow> Rows { get; private set; } = [];

    private string? _loadedFor;

    protected override async Task OnParametersSetAsync()
    {
        if (_loadedFor == PersonId)
            return;

        _loadedFor = PersonId;
        Rows = [];
        try
        {
            var listedNames = ListedChatNames.Of(AppState);
            var stored = await SummaryStore.GetAll(DialogKind.Group).ConfigureAwait(true);
            var groups = stored.Select(item => listedNames.Renamed(item.Summary)).ToList();
            // Numbered among all the groups, as on the Global page, not among the common ones alone.
            var names = new GlobalChatNames(groups);
            var dayBoundary = AppState.StatisticsSettings.DayBoundary;
            var common = new GroupsInCommon(groups, AppState.OwnerUserId);
            Rows =
            [
                .. common.With(PersonId).Select(group => new GroupInCommonRow(
                    group.Group.DialogId,
                    names.Of(group.Group),
                    group.TheirMessagesCount,
                    group.Group.Owner.MessagesCount,
                    group.Group.All.MessagesCount,
                    dayBoundary.DayOf(group.Group.LastMessageDate))),
            ];
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to read the group summaries for the groups in common");
        }
    }

    protected string Note =>
        $"The groups of mine where this person wrote, matched by their account among the authors kept in the Global summaries " +
        $"of my groups: {NumberFormat.Quantity(Rows.Count, "group")}. The numbers are each group's whole history as of its " +
        "last summary, whatever period this page shows.";
}
