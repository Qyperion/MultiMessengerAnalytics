using AntDesign;
using AntDesign.TableModels;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalChatsComparisonTabComponent : GlobalTabBase
{
    protected GlobalChatsView View => GetOrCompute(nameof(View), () => new GlobalChatsView(Result, Presentation.ChatNames));

    /// <summary>Empty is the default pair.</summary>
    [Parameter] public IReadOnlyList<string> CompareKeys { get; set; } = [];

    [Parameter] public EventCallback<IReadOnlyList<string>> CompareKeysChanged { get; set; }

    protected bool ShowFloored
    {
        get => _showFloored;
        set
        {
            _showFloored = value;
            TablePageIndex = 1;
        }
    }

    private bool _showFloored;

    protected int BelowFloorCount => View.BelowFloorCount;
    protected bool HasFloored => View.BelowFloorCount > 0;
    protected IReadOnlyList<ChatRowVm> VisibleRows =>
        GetOrCompute($"rows:{ShowFloored}:{_groupsInCommonVersion}", () => WithGroupsInCommon(View.VisibleRows(ShowFloored)));

    [Inject]
    protected IGlobalSummaryStore SummaryStore { get; set; } = default!;

    private (GlobalAnalysisResult Result, DtoChat[] Groups)? _groupsInCommonOf;
    private GroupsInCommon? _groupsInCommon;
    private GlobalChatNames? _groupNames;
    private int _groupsInCommonVersion;

    private bool HasGroupsInCommon => !IsGroup && _groupsInCommon is { IsEmpty: false };

    // The groups' summaries are another scope's, read again with each private result and with a new list of groups,
    // which may rename one.
    protected override async Task OnParametersSetAsync()
    {
        var groupsInCommonOf = (Result, AppState.Chats);
        if (IsGroup || _groupsInCommonOf == groupsInCommonOf)
            return;

        _groupsInCommonOf = groupsInCommonOf;
        try
        {
            var stored = await SummaryStore.GetAll(DialogKind.Group).ConfigureAwait(true);
            var listedNames = ListedChatNames.Of(AppState);
            var groups = stored.Select(group => listedNames.Renamed(group.Summary)).ToList();
            _groupsInCommon = new GroupsInCommon(groups, AppState.OwnerUserId);
            _groupNames = new GlobalChatNames(groups);
            _groupsInCommonVersion++;
            RefreshVisibleColumns();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to read the group summaries for the Global chats tab");
        }
    }

    private IReadOnlyList<ChatRowVm> WithGroupsInCommon(IReadOnlyList<ChatRowVm> rows)
    {
        if (!HasGroupsInCommon || _groupsInCommon is not { } common || _groupNames is not { } names)
            return rows;

        return
        [
            .. rows.Select(row => common.With(row.DialogId) is { Count: > 0 } groups
                ? row with
                {
                    SharedGroupsCount = groups.Count,
                    SharedGroupNames = [.. groups.Select(group => names.Of(group.Group))],
                }
                : row),
        ];
    }

    private const string SharedGroupSeparator = " · ";

    protected static string BusiestSharedGroups(ChatRowVm row) =>
        string.Join(SharedGroupSeparator, row.SharedGroupNames.Take(ChatTableColumns.NamedSharedGroups));

    protected static string AllSharedGroups(ChatRowVm row) => string.Join(SharedGroupSeparator, row.SharedGroupNames);

    protected const int ChatsPerPage = ChatTableOrder.PageSize;

    protected int TablePageIndex { get; private set; } = 1;

    protected IReadOnlyList<ChatRowVm> TablePageRows => ChatTableOrder.Page(VisibleRows, _sort, TablePageIndex);

    /// <summary>Keys the table: a column reused in another set keeps its sort, so the table is built anew.</summary>
    protected string TableLayout { get; private set; } = "";

    private ChatTableSort? _sort;

    private GlobalAnalysisResult? _pagedResult;

    protected void OnTableChange(QueryModel<ChatRowVm> query)
    {
        var sort = query.SortModel.FirstOrDefault(model => model.SortDirection != SortDirection.None) is { } model
            ? new ChatTableSort(model.FieldName, model.SortDirection == SortDirection.Descending)
            : null;
        TablePageIndex = sort == _sort ? query.PageIndex : 1;
        _sort = sort;
    }

    protected string? HintOf(string columnKey) => ChatTableColumns.HintOf(columnKey, IsGroup, HelpContext);

    protected static string FormatLength(double? length) => length is { } value ? NumberFormat.Average(value) : Placeholder.Missing;

    protected static string FormatRichness(double? richness) => richness is { } value ? NumberFormat.Decimal3(value) : Placeholder.Missing;

    protected string? RowClassName(RowData<ChatRowVm> row) => MemberHighlight.RowClassFor(HighlightedChatId, row.Data.ChatKey);

    /// <summary><see langword="null"/> is the scope's default set.</summary>
    [Parameter] public IReadOnlyList<string>? ColumnKeys { get; set; }

    [Parameter] public EventCallback<IReadOnlyList<string>?> ColumnKeysChanged { get; set; }

    private IReadOnlySet<string> _visibleColumnKeys = new HashSet<string>();

    private SourceData KnownData => Result.KnownData;

    protected bool TellsCallDurations => Tells(SourceData.CallDurations);

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        RefreshVisibleColumns();

        if (!ReferenceEquals(_pagedResult, Result))
        {
            _pagedResult = Result;
            TablePageIndex = 1;
        }
    }

    private void RefreshVisibleColumns()
    {
        _visibleColumnKeys = ChatTableColumns.VisibleKeys(IsGroup, ColumnKeys, KnownData, HasGroupsInCommon);

        var layout = string.Create(CultureInfo.InvariantCulture,
            $"{Scope}:{TellsCallDurations}:{string.Join(',', _visibleColumnKeys.Order(StringComparer.Ordinal))}");
        if (layout != TableLayout)
        {
            TableLayout = layout;
            _sort = null;
            TablePageIndex = 1;
        }
    }

    protected IReadOnlyList<ChatTableColumn> OfferedColumns => ChatTableColumns.OfferedIn(IsGroup, KnownData, HasGroupsInCommon);
    protected bool IsDefaultColumnSet => ChatTableColumns.Normalize(IsGroup, ColumnKeys, KnownData, HasGroupsInCommon) is null;

    protected bool IsColumnShown(string key) => _visibleColumnKeys.Contains(key);
    protected bool IsColumnHidden(string key) => !IsColumnShown(key);

    protected static string ChatColumnWidth => CssPx.Of(ChatTableColumns.ChatColumnWidthPx);

    protected static ChatTableColumn ColumnOf(string key) => ChatTableColumns.Get(key);

    protected string TableScrollX => ChatTableColumns.TotalWidthPx(_visibleColumnKeys).ToString(CultureInfo.InvariantCulture);

    protected Task ToggleColumnAsync(string key, bool shown)
    {
        var selected = _visibleColumnKeys.ToHashSet(StringComparer.Ordinal);
        if (shown)
            selected.Add(key);
        else
            selected.Remove(key);

        return ColumnKeysChanged.InvokeAsync(ChatTableColumns.Normalize(IsGroup, selected, KnownData, HasGroupsInCommon));
    }

    protected Task ResetColumnsAsync() => ColumnKeysChanged.InvokeAsync(null);
}
