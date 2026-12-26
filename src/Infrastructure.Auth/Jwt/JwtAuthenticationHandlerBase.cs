using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.Infrastructure.Auth.Exceptions;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Text.Encodings.Web;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Jwt;

public abstract class JwtAuthenticationHandlerBase(
    IOptionsMonitor<JwtAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IJwtService jwtService,
    IUserWrapper userWrapper)
    : AuthenticationHandler<JwtAuthenticationOptions>(options, logger, encoder)
{
    protected abstract Task<string?> ReadTokenAsync();

    protected virtual Task OnTokenRejectedAsync() => Task.CompletedTask;

    protected sealed override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        userWrapper.User = null;

        var jwtString = await ReadTokenAsync().ConfigureAwait(false);
        // No token is the normal state before sign-in, not a rejected one: a failure would log a line on every request.
        if (string.IsNullOrEmpty(jwtString))
            return AuthenticateResult.NoResult();

        JwtSecurityToken token;
        try
        {
            token = jwtService.DecodeJwt(jwtString);
        }
        catch (JwtDecodingException ex)
        {
            await OnTokenRejectedAsync().ConfigureAwait(false);
            return AuthenticateResult.Fail(ex);
        }

        var principal = UserPrincipal.FromClaims(token.Claims);
        userWrapper.User = principal;

        return AuthenticateResult.Success(new AuthenticationTicket(principal, JwtAuthenticationOptions.AuthenticationScheme));
    }
}
