using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class UserStatTableComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<TableStatItem> Stats { get; set; } = [];

    /// <summary>An aggregate entry (User == null) renders as an "All" column.</summary>
    [Parameter, EditorRequired] public IEnumerable<UserMessagesStatistics> Users { get; set; } = [];

    /// <summary>Null renders the bare table, without a card.</summary>
    [Parameter] public string? Title { get; set; }

    [Parameter] public string StatColumnTitle { get; set; } = "";

    protected ComparisonTableModel Model => ComparisonTableModel.ForUsers(Stats, Users);
}
