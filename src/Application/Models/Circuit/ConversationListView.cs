using AntDesign.TableModels;

namespace MultiMessengerAnalytics.Application.Models.Circuit;

/// <summary>What one chat list shows on the user's return within the circuit: a reload or another account starts it
/// afresh, a refresh of the list keeps it. The page size is not kept.</summary>
public sealed class ConversationListView
{
    public string? SearchText { get; set; }

    public int Page { get; set; } = 1;

    /// <summary>A copy of the table's last query: it carries the columns' comparers, so the rows come back in the same
    /// order before the table reports its own.</summary>
    public QueryModel? Order { get; set; }
}
