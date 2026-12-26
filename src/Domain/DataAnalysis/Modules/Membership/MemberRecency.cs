namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

/// <param name="DaysQuiet">Statistics days from the member's last message to the group's.</param>
public sealed record MemberRecency(string UserId, DateTime LastMessageDate, int DaysQuiet, RecencyClass Recency);
