namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

public sealed record FileExtensionCount(string Extension, int Count);

public sealed record AlbumAggregate(int MessageCount, DateTime Date, string FromId);

/// <summary>Higher is better for every Telegram dice emoji (the 🎰 jackpot is 64).</summary>
public sealed record DiceEmojiStat(string Emoji, int Count, int MinValue, int MaxValue);
