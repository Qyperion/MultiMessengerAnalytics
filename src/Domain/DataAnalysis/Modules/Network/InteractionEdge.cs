namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

public readonly record struct InteractionEdge(string FromUserId, string ToUserId, int Count);
