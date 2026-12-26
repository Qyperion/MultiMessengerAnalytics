namespace MultiMessengerAnalytics.Application.Models;

public class CacheEntryViewModel
{
    public string Store { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;

    // Null until the entry is decrypted, which happens only once its row is on the shown page.
    public string? TypeName { get; set; }
    public string? ValueJson { get; set; }
}
