namespace MultiMessengerAnalytics.Domain.Models;

public record TextEntity
{
    public TextEntityType Type { get; set; }

    /// <summary>In UTF-16 code units into <see cref="Message.Text"/>.</summary>
    public int Offset { get; set; }
    public int Length { get; set; }

    /// <summary>Only for a <see cref="TextEntityType.TextUrl"/>.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Only for a <see cref="TextEntityType.MentionName"/>.</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>Null for an empty or out-of-range span, so a malformed entity is skipped, not thrown on.</summary>
    public string? SliceOf(string? text) =>
        string.IsNullOrEmpty(text) || Offset < 0 || Length <= 0 || Length > text.Length - Offset
            ? null
            : text.Substring(Offset, Length);
}
