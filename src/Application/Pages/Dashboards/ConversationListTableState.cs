using AntDesign;
using AntDesign.TableModels;

using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Pages.Dashboards;

/// <summary>What a list page hands its table; the callbacks re-render the page, which pages and sorts the rows.</summary>
public sealed record ConversationListTableState<TRow>
{
    public required IReadOnlyList<TRow> PageRows { get; init; }

    public required int RowCount { get; init; }

    public required int PageSize { get; init; }

    public required int PageNumber { get; init; }

    public required bool IsLoading { get; init; }

    public required Func<string, SortDirection?> SortOf { get; init; }

    public required Func<string, bool> IsCached { get; init; }

    /// <summary>An AntDesign icon name.</summary>
    public required string FallbackIcon { get; init; }

    public required string MessagesTitle { get; init; }

    public required string? MessagesHint { get; init; }

    public required string LastMessageTitle { get; init; }

    public required string EmptyText { get; init; }

    /// <summary>The noun the pagination counts in, singular.</summary>
    public required string Unit { get; init; }

    public required EventCallback<QueryModel<TRow>> OnSortChange { get; init; }

    public required EventCallback<PaginationEventArgs> OnPageChange { get; init; }

    public required EventCallback<string> OnOpen { get; init; }
}
