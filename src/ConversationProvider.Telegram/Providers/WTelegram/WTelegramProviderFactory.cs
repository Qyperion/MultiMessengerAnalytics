using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;

using Serilog;

using WTelegram;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram;

public class WTelegramProviderFactory(TelegramApiSettings telegramApiSettings, IApiCallRecorder recorder) : IDataProviderFactory
{
    // A misconfigured Proactive setup can still recover from FLOOD_WAIT instead of throwing immediately.
    private const int ProactiveFloodRetryFloorSeconds = 30;

    public string ProviderName => TelegramConversationProviderInfo.Name;

    public async Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(sessionId))
            throw new ArgumentException("Invalid session id!", nameof(sessionId));

        var rateLimitingSettings = telegramApiSettings.RateLimiting;
        var floodRetryThreshold = FloodRetryThresholdSeconds(rateLimitingSettings);
        FloodWaitLogTap.EnsureInstalled(recorder, floodRetryThreshold);

        var credentials = await CredentialsFor(cache).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        var client = await OpenClientAsync(cache, credentials).ConfigureAwait(false);

        // From here the client owns the session store; disposing it on any failure closes both.
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ResumeSessionAsync(client).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            client.FloodRetryThreshold = floodRetryThreshold;
            return new TelegramDataProvider(BuildClientChain(client, sessionId, rateLimitingSettings));
        }
        catch
        {
            await client.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>A corrupted session is replaced by an empty one.</summary>
    private static async Task<Client> OpenClientAsync(IConversationProviderCache cache, ApiCredentials credentials)
    {
        var sessionStore = await WTelegramSessionStore.CreateAsync(cache).ConfigureAwait(false);
        try
        {
            return new Client(WTelegramClientConfig.Create(credentials), sessionStore);
        }
        catch (WTException ex) when (IsCorruptedSessionFileException(ex))
        {
            Log.Warning(ex, "Session corrupted ({Length} bytes). Clearing and retrying.", sessionStore.Length);
            await sessionStore.DisposeAsync().ConfigureAwait(false);

            await cache.SetAuth(WTelegramSessionStore.SessionCacheKey, []).ConfigureAwait(false);
            var emptyStore = await WTelegramSessionStore.CreateAsync(cache).ConfigureAwait(false);
            try
            {
                return new Client(WTelegramClientConfig.Create(credentials), emptyStore);
            }
            catch
            {
                await emptyStore.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        catch
        {
            await sessionStore.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>A failure that passes throws as a broken connection, so the account stays one to open again; any other
    /// leaves the client signed out.</summary>
    internal static async Task ResumeSessionAsync(Client client)
    {
        // Nobody signed in with this session yet.
        if (client.UserId == 0)
            return;

        try
        {
            // By default the client answers any error here, one of the server's own too, by signing the account out for good.
            // No cancellable overload; Create checks the token before and after.
            await client.LoginUserIfNeeded(reloginOnFailedResume: false).ConfigureAwait(false);
        }
        catch (Exception ex) when (!ConnectivityFault.IsTransient(ex))
        {
            if (TelegramErrorClassifier.AsProviderFailure(ex, TelegramConversationProviderInfo.MessengerDisplayName)
                is TransientProviderException or ProviderThrottledException)
                throw new IOException(ex.Message, ex);

            // DataProviderLocator throws SessionCorruptedException for it, which triggers the re-login flow.
            Log.Warning(ex, "LoginUserIfNeeded failed. Session may be expired/revoked.");
        }
    }

    private FloodCooldownTelegramApiClient BuildClientChain(Client client, string sessionId, RateLimitingSettings settings)
    {
        var apiClient = new WTelegramApiClient(client);
        var reconnectingClient = new ReconnectingTelegramApiClient(apiClient, apiClient.ReopenIfLostAsync);
        var loggingClient = new LoggingTelegramApiClient(reconnectingClient, recorder, sessionId);
        // Outermost, so its flood cooldown is not counted as call duration.
        return new FloodCooldownTelegramApiClient(ApplyRateLimiting(loggingClient, settings));
    }

    // WTelegramClient encrypts the session with the API hash, so it reads back only with the pair it signed in with.
    internal async Task<ApiCredentials> CredentialsFor(IConversationProviderCache cache) =>
        await cache.GetKeptApiCredentials().ConfigureAwait(false) ?? new ApiCredentials(telegramApiSettings.ApiId, telegramApiSettings.ApiHash);

    /// <summary>WTelegramClient (≤ 4.4.x) has no exception type for this; its message is the only signal.</summary>
    private static bool IsCorruptedSessionFileException(WTException ex)
        => ex.Message?.Contains("Exception while reading session file", StringComparison.Ordinal) == true;

    private static int FloodRetryThresholdSeconds(RateLimitingSettings settings) => settings.Mode switch
    {
        RateLimitingMode.None => 0,
        RateLimitingMode.Reactive => settings.FloodRetryThresholdSeconds,
        RateLimitingMode.Proactive => Math.Max(settings.FloodRetryThresholdSeconds, ProactiveFloodRetryFloorSeconds),
        _ => throw new ArgumentOutOfRangeException(nameof(settings), settings.Mode, "Unknown Telegram rate-limiting mode.")
    };

    private static ITelegramApiClient ApplyRateLimiting(ITelegramApiClient clientApi, RateLimitingSettings settings)
    {
        if (settings.Mode != RateLimitingMode.Proactive)
            return clientApi;

        return new RateLimitedTelegramApiClient(clientApi, settings);
    }
}
