using AwesomeAssertions;

using Microsoft.IdentityModel.Tokens;

using MultiMessengerAnalytics.Infrastructure.Auth.Exceptions;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Settings;

using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.Auth.Services;

public class JwtServiceTests
{
    [Fact]
    public void GenerateNewJwt_UsesUtcLifetimeWithoutTimezoneBias()
    {
        // Arrange
        var context = CreateContext();
        var before = DateTime.UtcNow.AddSeconds(-1);

        var jwt = context.Service.GenerateNewJwt(CreateRequiredClaims());

        var after = DateTime.UtcNow.AddSeconds(1);

        // Act
        var token = new JwtSecurityTokenHandler().ReadJwtToken(jwt);

        // Assert
        token.ValidFrom.Should().BeOnOrAfter(before);
        token.ValidFrom.Should().BeOnOrBefore(after);
        token.ValidTo.Should().BeCloseTo(token.ValidFrom.AddDays(365), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void DecodeJwt_WithValidToken_ReturnsExpectedClaims()
    {
        // Arrange
        var context = CreateContext();
        var jwt = context.Service.GenerateNewJwt(CreateRequiredClaims());

        // Act
        var token = context.Service.DecodeJwt(jwt);

        // Assert
        token.Claims.Should().Contain(claim => claim.Type == ClaimTypes.Sid);
        token.Claims.Should().Contain(claim => claim.Type == ClaimTypes.Version && claim.Value == "1");
        token.Claims.Should().Contain(claim => claim.Type == CustomClaimTypes.DecryptionKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void DecodeJwt_WithMissingToken_ThrowsJwtDecodingException(string jwtString)
    {
        // Arrange
        var context = CreateContext();

        // Act
        var act = () => context.Service.DecodeJwt(jwtString);

        // Assert
        act.Should().Throw<JwtDecodingException>();
    }

    [Fact]
    public void DecodeJwt_WithInvalidSignature_ThrowsJwtDecodingException_WithWhatTheValidationSaid()
    {
        // Arrange
        var context = CreateContext();
        var jwt = CreateToken(context.Settings, CreateRequiredClaims(), key: new string('w', 64));

        // Act
        var act = () => context.Service.DecodeJwt(jwt);

        // Assert
        act.Should().Throw<JwtDecodingException>().WithInnerException<SecurityTokenException>();
    }

    [Fact]
    public void DecodeJwt_WithExpiredToken_ThrowsJwtDecodingException()
    {
        // Arrange
        var context = CreateContext();
        var jwt = CreateToken(
            context.Settings,
            CreateRequiredClaims(),
            notBefore: DateTime.UtcNow.AddMinutes(-10),
            expires: DateTime.UtcNow.AddMinutes(-5));

        // Act
        var act = () => context.Service.DecodeJwt(jwt);

        // Assert
        act.Should().Throw<JwtDecodingException>();
    }

    [Fact]
    public void DecodeJwt_WithWrongIssuer_ThrowsJwtDecodingException()
    {
        // Arrange
        var context = CreateContext();
        var jwt = CreateToken(context.Settings, CreateRequiredClaims(), issuer: "WrongIssuer");

        // Act
        var act = () => context.Service.DecodeJwt(jwt);

        // Assert
        act.Should().Throw<JwtDecodingException>();
    }

    [Fact]
    public void DecodeJwt_WithWrongAudience_ThrowsJwtDecodingException()
    {
        // Arrange
        var context = CreateContext();
        var jwt = CreateToken(context.Settings, CreateRequiredClaims(), audience: "WrongAudience");

        // Act
        var act = () => context.Service.DecodeJwt(jwt);

        // Assert
        act.Should().Throw<JwtDecodingException>();
    }

    [Fact]
    public void GenerateNewJwt_WithDuplicateClaims_KeepsFirstClaimPerType()
    {
        // Arrange
        var context = CreateContext();
        var claims = CreateRequiredClaims()
            .Concat(
            [
                new Claim(CustomClaimTypes.DataProvider, "first"),
                new Claim(CustomClaimTypes.DataProvider, "second"),
            ]);

        var jwt = context.Service.GenerateNewJwt(claims);
        var token = context.Service.DecodeJwt(jwt);

        // Act
        var dataProviderClaims = token.Claims.Where(claim => claim.Type == CustomClaimTypes.DataProvider).ToList();

        // Assert
        dataProviderClaims.Should().ContainSingle();
        dataProviderClaims[0].Value.Should().Be("first");
    }

    [Fact]
    public void DecodeJwt_WithVersionAndCustomClaims_PreservesClaims()
    {
        // Arrange
        var context = CreateContext();
        var claims = CreateRequiredClaims()
            .Concat(
            [
                new Claim(CustomClaimTypes.DataProvider, "Telegram"),
                new Claim(CustomClaimTypes.UserSettings, "7"),
            ]);
        var jwt = context.Service.GenerateNewJwt(claims);

        // Act
        var token = context.Service.DecodeJwt(jwt);

        // Assert
        token.Claims.Should().Contain(claim => claim.Type == ClaimTypes.Version && claim.Value == "1");
        token.Claims.Should().Contain(claim => claim.Type == CustomClaimTypes.DataProvider && claim.Value == "Telegram");
        token.Claims.Should().Contain(claim => claim.Type == CustomClaimTypes.UserSettings && claim.Value == "7");
    }

    [Fact]
    public void DecodeJwt_WithVersionMismatch_ThrowsJwtDecodingException()
    {
        // Arrange
        var context = CreateContext();
        var claims = CreateRequiredClaims(version: 99);
        var jwt = CreateToken(context.Settings, claims);

        // Act
        var act = () => context.Service.DecodeJwt(jwt);

        // Assert
        act.Should().Throw<JwtDecodingException>().WithMessage("*\"99\", not 1*");
    }

    [Fact]
    public void DecodeJwt_WithoutRequiredClaims_ThrowsJwtDecodingException()
    {
        // Arrange
        var context = CreateContext();
        var jwt = CreateToken(context.Settings, [new Claim(ClaimTypes.Version, "1")]);

        // Act
        var act = () => context.Service.DecodeJwt(jwt);

        // Assert
        act.Should().Throw<JwtDecodingException>();
    }

    private static JwtContext CreateContext()
    {
        var settings = new JwtSettings
        {
            Version = 1,
            Issuer = "MultiMessengerAnalytics.UnitTests",
            Key = new string('s', 64),
        };

        return new JwtContext(settings, new JwtService(settings, CreateValidationParameters(settings)));
    }

    private static TokenValidationParameters CreateValidationParameters(JwtSettings settings) =>
        new()
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = settings.Issuer,
            ValidAudience = settings.Issuer,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key)),
            ClockSkew = TimeSpan.Zero,
        };

    private static string CreateToken(
        JwtSettings settings,
        IEnumerable<Claim> claims,
        string? key = null,
        string? issuer = null,
        string? audience = null,
        DateTime? notBefore = null,
        DateTime? expires = null)
    {
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key ?? settings.Key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256Signature);
        var token = new JwtSecurityToken(
            issuer: issuer ?? settings.Issuer,
            audience: audience ?? settings.Issuer,
            claims: claims,
            notBefore: notBefore ?? DateTime.UtcNow.AddMinutes(-1),
            expires: expires ?? DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static Claim[] CreateRequiredClaims(int version = 1) =>
    [
        new(ClaimTypes.Sid, Guid.NewGuid().ToString()),
        new(ClaimTypes.Version, version.ToString(CultureInfo.InvariantCulture)),
        new(CustomClaimTypes.DecryptionKey, "unit-test-decryption-key"),
    ];

    private sealed record JwtContext(JwtSettings Settings, JwtService Service);
}
