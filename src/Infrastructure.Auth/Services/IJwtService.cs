using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Services;

public interface IJwtService
{
    JwtSecurityToken DecodeJwt(string jwtString);
    string GenerateNewJwt(IEnumerable<Claim> claims);
}
