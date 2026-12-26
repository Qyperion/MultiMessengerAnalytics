using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;

using System.Globalization;
using System.Security.Claims;
using System.Security.Principal;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

public class UserPrincipal : ClaimsPrincipal
{
    private readonly Lazy<TimeZoneInfo?> _timezone;
    private readonly Lazy<ZoneTimeline?> _zoneTimeline;

    public UserPrincipal(IIdentity identity) : base(identity)
    {
        // Claims never change (a new choice mints a new principal), and every list row reads the zone.
        _timezone = new Lazy<TimeZoneInfo?>(() => TimeZoneClaim.Parse(GetClaimValueByType(CustomClaimTypes.Timezone)));
        _zoneTimeline = new Lazy<ZoneTimeline?>(() => Timezone is { } zone
            ? new ZoneTimeline(zone, ZonePeriodsClaim.Parse(GetClaimValueByType(CustomClaimTypes.ZonePeriods)))
            : null);
    }

    public static UserPrincipal FromClaims(IEnumerable<Claim> claims) =>
        new(new ClaimsIdentity(claims, JwtAuthenticationOptions.AuthenticationScheme));

    public string? SessionId => GetClaimValueByType(ClaimTypes.Sid);

    public string? DecryptionKey => GetClaimValueByType(CustomClaimTypes.DecryptionKey);

    public string? DataProvider => GetClaimValueByType(CustomClaimTypes.DataProvider);

    /// <summary>The default zone: the one of every day outside the periods of <see cref="ZoneTimeline"/>.</summary>
    public TimeZoneInfo? Timezone => _timezone.Value;

    public ZoneTimeline? ZoneTimeline => _zoneTimeline.Value;

    public UserSettings Settings =>
        uint.TryParse(GetClaimValueByType(CustomClaimTypes.UserSettings), out var settings)
            ? (UserSettings)settings
            : UserSettings.None;

    public CultureInfo? RegionalFormatCulture => RegionalFormatClaim.Parse(GetClaimValueByType(CustomClaimTypes.RegionalFormat));

    /// <summary><see langword="null"/> when never customized.</summary>
    public string? StatisticsSettingsJson => GetClaimValueByType(CustomClaimTypes.StatisticsSettings);

    private string? GetClaimValueByType(string type) => FindFirst(type)?.Value;
}
