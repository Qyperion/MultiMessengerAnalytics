namespace MultiMessengerAnalytics.Application.Models.Circuit;

/// <summary>The provider's figures at load time; a re-open compares the provider against them.</summary>
public readonly record struct LoadedCursor(int? MessagesCount, string? LastMessageId);
