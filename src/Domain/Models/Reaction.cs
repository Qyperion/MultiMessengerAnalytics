namespace MultiMessengerAnalytics.Domain.Models;

public class Reaction
{
    public string Emoji { get; set; } = string.Empty;
    public int Count { get; set; }
    public bool IsCustomEmoji { get; set; }

    /// <summary>
    /// Partial: fewer ids than <see cref="Count"/> is normal (hidden reactors, pagination caps, older fetches) and none
    /// when identities were never fetched, so <see cref="Count"/> stays authoritative for totals.
    /// </summary>
    public IReadOnlyList<string> ReactorUserIds { get; set; } = [];
}
