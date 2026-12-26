using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using System.Web;

namespace MultiMessengerAnalytics.Application.Pages.Global;

public sealed record GlobalStatisticsUrlState(
    DialogKind Scope,
    string? TabKey = null,
    string? SubTabKey = null,
    IReadOnlyList<string>? ColumnKeys = null,
    IReadOnlyList<string>? CompareKeys = null)
{
    private const string ChatColumnsQueryKey = "cols";
    private const string ComparedChatsQueryKey = "cmp";

    public static GlobalStatisticsUrlState Parse(string uri, IReadOnlyList<StatTabDefinition> tabs)
    {
        var query = HttpUtility.ParseQueryString(new Uri(uri).Query);

        var scope = AppRoutes.GlobalScopeIn(uri) ?? DialogKind.Private;

        var tab = query[StatTabUrlState.TabQueryKey];
        var knownTab = !string.IsNullOrEmpty(tab) && tabs.Any(definition => definition.Key == tab) ? tab : null;

        return new GlobalStatisticsUrlState(
            scope,
            knownTab,
            knownTab is null ? null : query[StatTabUrlState.SubTabQueryKey],
            ChatTableColumns.Normalize(scope == DialogKind.Group, ChatTableColumns.ParseQueryValue(query[ChatColumnsQueryKey])),
            ComparedChatsSelection.ParseQueryValue(query[ComparedChatsQueryKey]));
    }

    public string ToUrl()
    {
        var url = AppRoutes.GlobalStatisticsFor(Scope);
        if (TabKey is not null)
            url += $"&{StatTabUrlState.TabQueryKey}={TabKey}";
        if (SubTabKey is not null)
            url += $"&{StatTabUrlState.SubTabQueryKey}={SubTabKey}";
        // Normalized keys are catalog identifiers, so the value needs no escaping.
        if (ColumnKeys is { } columnKeys)
            url += $"&{ChatColumnsQueryKey}={ChatTableColumns.ToQueryValue(columnKeys)}";
        // Chat keys (a kind digit, a colon, a numeric id) need no escaping either.
        if (CompareKeys is { } compareKeys)
            url += $"&{ComparedChatsQueryKey}={ComparedChatsSelection.ToQueryValue(compareKeys)}";

        return url;
    }
}
