namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

/// <summary>UserAId sorts ordinally before UserBId, so each pair has one key; never a self-pair.</summary>
public readonly record struct CoAttendancePair(string UserAId, string UserBId, int SharedSessions);
