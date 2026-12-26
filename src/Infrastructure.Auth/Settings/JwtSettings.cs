namespace MultiMessengerAnalytics.Infrastructure.Auth.Settings;

public class JwtSettings : IJwtSettings
{
    /// <summary>Also the cache format version: raising it invalidates every token and the whole cache, provider
    /// sign-ins included (the session list survives). A cache record format change raises it too.</summary>
    public int Version { get; set; }

    public string Issuer { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;
}
