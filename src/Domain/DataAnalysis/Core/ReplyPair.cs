namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Index into the source message list; a reply timestamped before its original yields no pair.</summary>
public readonly record struct ReplyPair(int ReplyIndex, double ResponseTimeMinutes);
