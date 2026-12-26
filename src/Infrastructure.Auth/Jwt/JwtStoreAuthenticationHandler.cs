using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

using System.Text.Encodings.Web;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Jwt;

public class JwtStoreAuthenticationHandler(
    IOptionsMonitor<JwtAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IJwtService jwtService,
    IUserWrapper userWrapper,
    IAuthTokenStore authTokenStore)
    : JwtAuthenticationHandlerBase(options, logger, encoder, jwtService, userWrapper)
{
    protected override Task<string?> ReadTokenAsync() => authTokenStore.GetToken();

    protected override Task OnTokenRejectedAsync() => authTokenStore.ClearToken();
}
