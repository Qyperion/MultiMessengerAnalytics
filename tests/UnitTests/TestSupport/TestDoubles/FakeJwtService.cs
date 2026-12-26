using MultiMessengerAnalytics.Infrastructure.Auth.Exceptions;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class FakeJwtService : IJwtService
{
    public JwtSecurityToken TokenToReturn { get; set; } = CreateToken();
    public bool ThrowOnDecode { get; set; }
    public string? LastDecodedToken { get; private set; }
    public int IssuedCount { get; private set; }

    public static JwtSecurityToken CreateToken(params Claim[] claims) =>
        new(claims: claims.Length == 0 ? [new Claim(ClaimTypes.Sid, Guid.NewGuid().ToString())] : claims);

    public JwtSecurityToken DecodeJwt(string jwtString)
    {
        LastDecodedToken = jwtString;
        if (ThrowOnDecode)
            throw new JwtDecodingException("invalid token");

        return TokenToReturn;
    }

    public string GenerateNewJwt(IEnumerable<Claim> claims)
    {
        IssuedCount++;
        return "new-jwt";
    }
}
