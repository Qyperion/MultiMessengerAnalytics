namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Share is 0..1 of the messages with an author; UserId is for cross-view highlighting only.</summary>
public sealed record LeaderboardRow(
    int Rank, string Name, int Messages, double Share,
    int Words, long Chars, double? MeanMessageLength, int MediaCount, string? UserId = null);
