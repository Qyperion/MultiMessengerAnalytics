using Microsoft.AspNetCore.Authentication;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Jwt;

public class JwtAuthenticationOptions : AuthenticationSchemeOptions
{
    public const string AuthenticationScheme = "Jwt";
    public const string CookieName = "Authorization";

    // The cookie that carries the token lives as long as the token, so a sign-in lasts until the token expires.
    public const int TokenLifetimeDays = 365;
}
