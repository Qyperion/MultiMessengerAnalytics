namespace MultiMessengerAnalytics.Infrastructure.Auth.Settings;

public interface IJwtSettings
{
    int Version { get; set; }

    string Issuer { get; set; }
}
