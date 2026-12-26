using Microsoft.IdentityModel.Tokens;

using MultiMessengerAnalytics.Infrastructure.Auth.Exceptions;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Settings;

using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Services;

public class JwtService(IJwtSettings jwtSettings, TokenValidationParameters validationParameters, TimeProvider? clock = null)
    : IJwtService
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public JwtSecurityToken DecodeJwt(string jwtString)
    {
        if (string.IsNullOrEmpty(jwtString))
            throw new JwtDecodingException("The token is empty.");

        var handler = new JwtSecurityTokenHandler();
        SecurityToken validatedToken;
        try
        {
            handler.ValidateToken(jwtString, validationParameters, out validatedToken);
        }
        catch (Exception e)
        {
            throw new JwtDecodingException(e.Message, e);
        }

        if (validatedToken is not JwtSecurityToken token)
            throw new JwtDecodingException("The token is not a JWT.");

        var versionString = token.Claims.FirstOrDefault(claim => claim.Type == ClaimTypes.Version)?.Value;
        if (!int.TryParse(versionString, CultureInfo.InvariantCulture, out var version) || version != jwtSettings.Version)
            throw new JwtDecodingException($"The token's version is \"{versionString}\", not {jwtSettings.Version}.");

        var sid = token.Claims.FirstOrDefault(claim => claim.Type == ClaimTypes.Sid)?.Value;
        var key = token.Claims.FirstOrDefault(claim => claim.Type == CustomClaimTypes.DecryptionKey)?.Value;
        if (string.IsNullOrEmpty(sid) || !Guid.TryParse(sid, out _) || string.IsNullOrEmpty(key))
            throw new JwtDecodingException("The token names no session or carries no decryption key.");

        return token;
    }

    public string GenerateNewJwt(IEnumerable<Claim> claims)
    {
        var credentials = new SigningCredentials(validationParameters.IssuerSigningKey, SecurityAlgorithms.HmacSha256Signature);
        var now = _clock.GetUtcNow().UtcDateTime;
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Audience = jwtSettings.Issuer,
            Subject = new ClaimsIdentity(claims.DistinctBy(claim => claim.Type)),
            NotBefore = now,
            Expires = now.AddDays(JwtAuthenticationOptions.TokenLifetimeDays),
            Issuer = jwtSettings.Issuer,
            IssuedAt = now,
            SigningCredentials = credentials,
        };
        var handler = new JwtSecurityTokenHandler();
        var secToken = handler.CreateToken(tokenDescriptor);
        var tokenString = handler.WriteToken(secToken);

        return tokenString;
    }
}
