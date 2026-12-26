namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

/// <summary><see cref="CumulativeNet"/> starts from 0: service messages cannot tell the earlier roster.</summary>
public sealed record MembershipChangePoint(DateTime Date, int CumulativeNet);
