using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>How the Global pages speak of getting a chat's messages: a session with a remote history downloads them,
/// an import reads them from the export already on this computer — nothing to download, no wait.</summary>
public readonly record struct GlobalRunWording(bool Downloads)
{
    public static GlobalRunWording Of(CircuitServices services) => new(services.Has(ProviderCapabilities.RemoteHistory));

    /// <summary>"a run downloads" / "a run reads".</summary>
    public string Gets => Downloads ? "downloads" : "reads";

    /// <summary>"were downloaded" / "were read".</summary>
    public string Got => Downloads ? "downloaded" : "read";

    /// <summary>"messages to download" / "messages to read".</summary>
    public string Get => Downloads ? "download" : "read";

    /// <summary>What has gone stale since the summaries were written, in one line.</summary>
    public string FreshnessSummary(int newMessagesCount, int recomputeCount)
    {
        var parts = new List<string>();
        if (newMessagesCount > 0)
        {
            parts.Add(Downloads
                ? $"{NumberFormat.Quantity(newMessagesCount, "chat")} {(newMessagesCount == 1 ? "has" : "have")} new messages"
                : $"{NumberFormat.Quantity(newMessagesCount, "chat")} changed in the new export");
        }
        if (recomputeCount > 0)
            parts.Add($"{NumberFormat.Quantity(recomputeCount, "chat")} {(recomputeCount == 1 ? "was" : "were")} summarized under previous settings");
        return string.Join(" · ", parts);
    }
}
