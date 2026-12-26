namespace MultiMessengerAnalytics.Application.Components;

/// <summary>The names the statistics pages cascade their values under, shared by the page that gives a value and the
/// components that take it.</summary>
public static class CascadeNames
{
    /// <summary>Global's chat tables pass the highlighted chat under this name too, so the member tables' highlight
    /// serves chats.</summary>
    public const string HighlightedMemberId = nameof(HighlightedMemberId);

    public const string HighlightedChatId = nameof(HighlightedChatId);

    public const string MemberColors = nameof(MemberColors);

    public const string MemberProfileLinks = nameof(MemberProfileLinks);

    public const string ProfileMemberId = nameof(ProfileMemberId);

    public const string StatTabLinks = nameof(StatTabLinks);

    public const string StatTabFlips = nameof(StatTabFlips);

    /// <summary>The page's tab tree with addresses, which the sticky strip lists.</summary>
    public const string PageTabs = nameof(PageTabs);

    public const string CardViews = nameof(CardViews);

    public const string ShownPeriod = nameof(ShownPeriod);

    /// <summary>The analysis of the whole history, also while a period slice of it is shown.</summary>
    public const string WholeHistory = nameof(WholeHistory);

    public const string IsPairOfGroupMembers = nameof(IsPairOfGroupMembers);
}
