namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

/// <summary>Attributed reactions only: a fan list is empty when Telegram never disclosed the reactors.</summary>
public readonly record struct FanCount(string UserId, int Count);
