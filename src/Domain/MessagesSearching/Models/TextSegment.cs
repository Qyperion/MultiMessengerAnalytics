namespace MultiMessengerAnalytics.Domain.MessagesSearching.Models;

public sealed record TextSegment
{
    public string Text { get; set; } = string.Empty;
    public bool IsHighlighted { get; set; }

    public static TextSegment Plain(string? text) => new() { Text = text ?? string.Empty };
}
