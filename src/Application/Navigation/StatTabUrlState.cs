using MultiMessengerAnalytics.Application.Models;

using System.Web;

namespace MultiMessengerAnalytics.Application.Navigation;

public sealed record StatTabUrlState(string? TabKey, string? SubTabKey, string? MemberId = null)
{
    public const string TabQueryKey = "tab";
    public const string SubTabQueryKey = "sub";
    public const string MemberQueryKey = "member";
    public const string PeriodQueryKey = "period";

    public AnalysisPeriod Period { get; init; } = AnalysisPeriod.AllTime;

    public static StatTabUrlState FromUri(string uri)
    {
        var query = HttpUtility.ParseQueryString(new Uri(uri).Query);
        return new(query[TabQueryKey], query[SubTabQueryKey], query[MemberQueryKey])
        {
            Period = AnalysisPeriod.Parse(query[PeriodQueryKey]),
        };
    }

    public static StatTabDefinition ResolveTab(IReadOnlyList<StatTabDefinition> visibleTabs, string? requestedKey) =>
        visibleTabs.FirstOrDefault(tab => tab.Key == requestedKey) ?? visibleTabs[0];

    public static string? ResolveSubTabKey(StatTabDefinition tab, string? requestedKey) => tab.Children.Count == 0
        ? null
        : (tab.Children.FirstOrDefault(child => child.Key == requestedKey) ?? tab.Children[0]).Key;

    // Tab keys and period values are catalog identifiers: no escaping, so they stay readable in the address bar.
    public static string ToQuery(string tabKey, string? subTabKey, string? memberId = null, AnalysisPeriod? period = null)
    {
        var query = $"?{TabQueryKey}={tabKey}";
        if (subTabKey is not null)
            query += $"&{SubTabQueryKey}={subTabKey}";
        if (memberId is not null)
            query += $"&{MemberQueryKey}={Uri.EscapeDataString(memberId)}";
        if (period?.QueryValue is { } periodValue)
            query += $"&{PeriodQueryKey}={periodValue}";

        return query;
    }
}
