using AntDesign;
using AntDesign.TableModels;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Pages.Dashboards;

public abstract class ScoutingListDashboardComponent<TRow> : ScoutingDashboardComponent where TRow : class, IConversationListRow
{
    protected override StateTopic SubscribedTopics => StateTopic.DialogsList | StateTopic.Scouting;

    protected int PageSize { get; set; } = StatisticsDisplayConstants.Tables.PageSize;

    // Clamped on read: a refresh, a search or a larger page size can shrink the list under the page shown.
    protected int PageNumber
    {
        get => PageNumberOf(FilteredRows.Count());
        set => RememberedPage = value;
    }

    protected int PageNumberOf(int rowCount) => Math.Clamp(RememberedPage, 1, Math.Max(1, (rowCount + PageSize - 1) / PageSize));

    protected abstract DialogListLink List { get; }

    private ConversationListView View => AppState.ListView(List);

    private int RememberedPage
    {
        get => View.Page;
        set => View.Page = value;
    }

    protected string? SearchText
    {
        get => View.SearchText;
        set => View.SearchText = value;
    }

    /// <summary>Null until the table reports its sort, or when the kept one sorts by a column this source lacks.</summary>
    protected QueryModel<TRow>? CurrentQuery => View.Order is QueryModel<TRow> order && order.SortModel
        .Where(sort => sort.SortDirection != SortDirection.None)
        .All(sort => ShowsColumn(sort.FieldName))
        ? order
        : null;

    /// <summary>Whether this source fills the column whose <c>DataIndex</c> is given.</summary>
    protected virtual bool ShowsColumn(string field) => true;

    /// <summary>Set once, when the table builds its columns: the arrow of the kept sort on return.</summary>
    protected SortDirection? RememberedSortOf(string field) => CurrentQuery?.SortModel
        .FirstOrDefault(sort => sort.FieldName == field && sort.SortDirection != SortDirection.None)?.SortDirection;

    protected string EmptyTableText(string noun) => string.IsNullOrWhiteSpace(SearchText)
        ? $"The chat list has no {noun}s."
        : $"No {noun} matches “{SearchText.Trim()}”.";

    /// <summary>What the heading and the pagination count in, singular.</summary>
    protected abstract string ListNoun { get; }

    protected virtual string EmptyNoun => ListNoun;

    protected abstract string PhotosLabel { get; }

    protected virtual string MessagesTitle => "Messages";

    protected virtual string? MessagesHint => null;

    protected virtual string LastMessageTitle => "Last message";

    protected virtual void Open(string conversationId) => OpenDialog(conversationId);

    protected string? HeaderFacts(ScoutingProgress progress) => progress.Total > 0 ? ListFacts(progress.Total, ListNoun) : null;

    /// <summary>A confirmed-absent photo counts as loaded, so a chat without one does not stall the bar.</summary>
    protected ScoutingProgress GetScoutingProgress()
    {
        var rows = SourceRows.ToList();
        var countsLoaded = rows.Count(row => row.MessagesCount.HasValue);
        var (loadedPhotoIds, failedPhotoIds) = PhotoIds;

        var photosLoaded = 0;
        var photosFailed = 0;
        lock (AppState.Lock)
        {
            foreach (var row in rows)
            {
                if (loadedPhotoIds.Contains(row.Id))
                    photosLoaded++;
                else if (failedPhotoIds.Contains(row.Id))
                    photosFailed++;
            }
        }

        return new ScoutingProgress(rows.Count, countsLoaded, photosLoaded, IsLoadingInProgress, photosFailed);
    }

    private (ISet<DialogId> Loaded, ISet<DialogId> Failed) PhotoIds => Kind switch
    {
        ConversationKind.Group => (AppState.LoadedGroupPhotoIds, AppState.FailedGroupPhotoIds),
        ConversationKind.Channel => (AppState.LoadedChannelPhotoIds, AppState.FailedChannelPhotoIds),
        _ => (AppState.LoadedPhotoDialogIds, AppState.FailedPhotoDialogIds),
    };

    protected ConversationListTableState<TRow> TableOf(IReadOnlyList<TRow> rows) => new()
    {
        PageRows = CurrentPageRows(rows),
        RowCount = rows.Count,
        PageSize = PageSize,
        PageNumber = PageNumberOf(rows.Count),
        IsLoading = IsLoadingInProgress,
        SortOf = RememberedSortOf,
        IsCached = HasCachedMessages,
        FallbackIcon = List.AvatarIcon,
        MessagesTitle = MessagesTitle,
        MessagesHint = MessagesHint,
        LastMessageTitle = LastMessageTitle,
        EmptyText = EmptyTableText(EmptyNoun),
        Unit = ListNoun,
        OnSortChange = EventCallback.Factory.Create<QueryModel<TRow>>(this, OnSortOrderChange),
        OnPageChange = EventCallback.Factory.Create<PaginationEventArgs>(this, HandlePageChange),
        OnOpen = EventCallback.Factory.Create<string>(this, Open),
    };

    protected abstract IEnumerable<TRow> SourceRows { get; }

    protected abstract IEnumerable<string> SearchableValues(TRow row);

    /// <summary>Searched beside <see cref="SearchableValues"/>, by a rule of its own; null where the list shows none.</summary>
    protected virtual string? SearchableUsername(TRow row) => null;

    protected abstract Task StartScoutingAsync();

    protected virtual void OnPageShown()
    {
    }

    /// <summary>Never keep it past one render: a refresh replaces the conversation arrays wholesale.</summary>
    protected IEnumerable<TRow> FilteredRows
    {
        get
        {
            if (string.IsNullOrWhiteSpace(SearchText))
                return SourceRows;

            var text = SearchText.Trim();
            return SourceRows.Where(row => SearchableValues(row).Any(value =>
                    !string.IsNullOrWhiteSpace(value) && value.Contains(text, StringComparison.InvariantCultureIgnoreCase))
                || UsernameLabel.Match(SearchableUsername(row), text) is not null);
        }
    }

    protected IReadOnlyList<TRow> CurrentPageRows() => CurrentPageRows([.. FilteredRows]);

    protected IReadOnlyList<TRow> CurrentPageRows(IReadOnlyList<TRow> filteredRows)
    {
        IEnumerable<TRow> orderedRows = CurrentQuery is null
            ? filteredRows
            : CurrentQuery.ExecuteQuery(filteredRows.AsQueryable());

        return [.. orderedRows
            .Skip((PageNumberOf(filteredRows.Count) - 1) * PageSize)
            .Take(PageSize)];
    }

    protected abstract ConversationKinds ListedKind { get; }

    // Only a typed address leads here when the messenger has no such conversations: the menu does not.
    protected override void OnAfterRender(bool firstRender)
    {
        base.OnAfterRender(firstRender);

        if (!AppState.Services.Offers(ListedKind))
            Navigation.NavigateTo(AppRoutes.Dashboard, replace: true);
    }

    protected override async Task OnInitializedAsync()
    {
        // Prerender and circuit get different ScopedAppState, so starting in both would launch two scouts.
        if (!IsPrerendering)
        {
            await StartScoutingAsync();
            await LoadCachedConversationIdsAsync();
        }
    }

    // The table's query holds its live columns, which go when the page does.
    protected void OnSortOrderChange(QueryModel<TRow> query) => View.Order = (QueryModel)query.Clone();

    protected void HandlePageChange(PaginationEventArgs args)
    {
        PageNumber = args.Page;
        PageSize = args.PageSize;
        OnPageShown();
    }

    protected void OnChangeSearch(string? value)
    {
        // Typing already applied the text through OnInput; the Enter/blur change after it must not reset the page.
        if (value == SearchText)
            return;

        SearchText = value;
        PageNumber = 1;
        OnPageShown();
    }
}
