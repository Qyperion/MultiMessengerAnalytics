using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Navigation;

/// <summary>Cascaded only in a group, so elsewhere a member name stays plain text.</summary>
public sealed class MemberProfileLinks(
    string dialogId, AnalysisPeriod period, IEnumerable<string> profiledMemberIds, Action<string> onMemberPicked)
{
    private readonly HashSet<string> _profiledMemberIds = profiledMemberIds.ToHashSet(StringComparer.Ordinal);

    public string? UrlFor(string? memberId) => memberId is not null && _profiledMemberIds.Contains(memberId)
        ? AppRoutes.DialogStatistics(dialogId)
          + StatTabUrlState.ToQuery(DialogStatTabKeys.MembersTabKey, DialogStatTabKeys.MemberProfileTabKey, memberId, period)
        : null;

    public void ReportPicked(string memberId) => onMemberPicked(memberId);
}
