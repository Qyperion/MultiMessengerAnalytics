using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Extensions;

public static class ConversationProviderInfoExtensions
{
    extension(IEnumerable<IConversationProviderInfo> infos)
    {
        /// <summary>Whether a session of this provider holds an imported file rather than a live sign-in.</summary>
        public bool ImportsFile(string? providerName) =>
            infos.Any(info => info.ProviderName == providerName && info.ImportsFile);

        public string MessengerNameOf(string? providerName) =>
            infos.FirstOrDefault(info => info.ProviderName == providerName)?.MessengerName ?? ProviderProfile.UnnamedMessenger;

        /// <summary>Null for a provider that signs in to an account, and for one that is not loaded.</summary>
        public FileImportGuide? ImportGuideOf(string? providerName) =>
            infos.FirstOrDefault(info => info.ProviderName == providerName)?.ImportGuide;
    }
}
