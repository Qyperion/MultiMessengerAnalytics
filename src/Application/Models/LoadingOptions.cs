using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Which Loading settings mean anything for the session's provider: an import has no download to keep and
/// no one to ask who reacted.</summary>
/// <param name="MessengerName">Whom the settings' texts name as the one the data is downloaded from and asked.</param>
public sealed record LoadingOptions(
    bool KeepsDownloadedData, bool FindsWhoReacted, string MessengerName = ProviderProfile.UnnamedMessenger)
{
    public bool Any => KeepsDownloadedData || FindsWhoReacted;

    public static LoadingOptions For(CircuitServices services) => new(
        services.Has(ProviderCapabilities.RemoteHistory), services.Has(ProviderCapabilities.ReactorLookup), services.MessengerName);
}
