using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

using System.Text.Encodings.Web;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Jwt;

public class JwtCookieAuthenticationHandler(
    IOptionsMonitor<JwtAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IJwtService jwtService,
    IUserWrapper userWrapper)
    : JwtAuthenticationHandlerBase(options, logger, encoder, jwtService, userWrapper)
{
    protected override Task<string?> ReadTokenAsync() =>
        Task.FromResult(Request.Cookies[JwtAuthenticationOptions.CookieName]);
}
