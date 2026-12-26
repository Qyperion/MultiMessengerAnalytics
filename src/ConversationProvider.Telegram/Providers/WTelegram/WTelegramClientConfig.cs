using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram;

/// <summary>Without the device fields WTelegramClient shows a generic "PC 64bit" in Telegram's Devices list.</summary>
public static class WTelegramClientConfig
{
    public const string DeviceModel = "MultiMessenger Analytics";

    private const string FallbackAppVersion = "1.0";

    /// <summary>Where to connect when no known address answers, for the calls of the flow that sets it; without it
    /// WTelegramClient takes its own default.</summary>
    internal static readonly AsyncLocal<string?> ServerAddress = new();

    public static string AppVersion { get; } = ReadAppVersion();

    public static Func<string, string?> Create(ApiCredentials credentials) => what => what switch
    {
        "api_id" => credentials.ApiId.ToString(CultureInfo.InvariantCulture),
        "api_hash" => credentials.ApiHash,
        "user_id" => "-1", // Any resumed user, so LoginUserIfNeeded skips the phone_number check
        "device_model" => DeviceModel,
        "app_version" => AppVersion,
        "system_version" => RuntimeInformation.OSDescription,
        "server_address" => ServerAddress.Value,
        _ => null // Supplied through Login(value)
    };

    // The informational version carries the commit hash after '+'; the Devices list needs only the release number.
    private static string ReadAppVersion()
    {
        var assembly = Assembly.GetEntryAssembly() ?? typeof(WTelegramClientConfig).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var release = version?.Split('+')[0];
        return string.IsNullOrWhiteSpace(release) ? FallbackAppVersion : release;
    }
}
