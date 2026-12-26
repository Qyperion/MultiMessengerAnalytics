using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>A messenger on the first screen of sign-in, with the ways into it in the order the providers are enabled.</summary>
/// <param name="LogoSrc">The first picture among its ways; null when none has one.</param>
public sealed record SignInMessenger(string Name, string? LogoSrc, IReadOnlyList<IConversationProviderInfo> Ways)
{
    /// <summary>The way to take at once: with nothing to choose or fill in beside it, a screen of its own would add only
    /// a click.</summary>
    public IConversationProviderInfo? DirectWay => Ways is [{ AcceptsOwnApiCredentials: false } way] ? way : null;

    /// <summary>What its tile says the chats are read from, so nobody expects to be asked for a password where there is
    /// only a file to choose.</summary>
    public string ReadFrom => (Ways.Any(way => !way.ImportsFile), Ways.Any(way => way.ImportsFile)) switch
    {
        (true, true) => "account or export file",
        (false, true) => "export file",
        _ => "account",
    };

    public static IReadOnlyList<SignInMessenger> Of(IEnumerable<IConversationProviderInfo> providers) =>
    [
        .. providers
            .GroupBy(provider => provider.MessengerName, StringComparer.Ordinal)
            .Select(ways => new SignInMessenger(ways.Key, ways.Select(way => way.ImageSrc).FirstOrDefault(src => src is not null), [.. ways])),
    ];

    /// <summary>The messengers the app reads, as the pages before sign-in name them: "Telegram, Signal and WhatsApp".</summary>
    public static string NamesOf(IEnumerable<IConversationProviderInfo> providers) => TextList.JoinWithAnd([.. Of(providers).Select(messenger => messenger.Name)]);

    /// <summary>The logo the first screen of sign-in shows for the messenger a provider leads into; null for a provider
    /// that is not loaded.</summary>
    public static string? LogoOf(IReadOnlyCollection<IConversationProviderInfo> providers, string? providerName) =>
        providers.FirstOrDefault(provider => provider.ProviderName == providerName) is { } way
            ? Of(providers).First(messenger => messenger.Name == way.MessengerName).LogoSrc
            : null;
}
