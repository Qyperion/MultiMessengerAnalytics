using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Extensions;

/// <summary>Kept in the session's auth store, so it is encrypted and deleted with the session.</summary>
public static class ConversationProviderCacheExtensions
{
    private const string ApiCredentialsKey = "apiCredentials";

    extension(IConversationProviderCache cache)
    {
        public Task KeepApiCredentials(ApiCredentials credentials) =>
            cache.SetAuth(ApiCredentialsKey, JsonSerializer.SerializeToUtf8Bytes(credentials));

        /// <returns><see langword="null"/> for a session that signed in with the app's own pair.</returns>
        public async Task<ApiCredentials?> GetKeptApiCredentials() =>
            await cache.GetAuth(ApiCredentialsKey).ConfigureAwait(false) is { Length: > 0 } bytes
                ? JsonSerializer.Deserialize<ApiCredentials>(bytes)
                : null;
    }
}
