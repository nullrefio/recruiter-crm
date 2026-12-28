using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Auth.Services;

public class TokenServiceTests : TestBase
{
    public TokenServiceTests(ITestOutputHelper outputHelper) : base(outputHelper, seedCast: false)
    {
    }

    private TokenValidationParameters Parameters() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidateAudience = true,
        ValidAudience = jwtSettings.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
    };

    [Fact]
    public void Create_Token_ValidatesAndCarriesUserIdAndEmail()
    {
        // Arrange
        var userId = Guid.NewGuid();

        // Act
        var (token, _) = tokenService.Create(userId, "someone@example.com");
        var principal = new JwtSecurityTokenHandler().ValidateToken(token, Parameters(), out _);

        // Assert
        Assert.Equal(userId.ToString(), principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.Equal("someone@example.com", principal.FindFirst(ClaimTypes.Email)?.Value);
    }

    [Fact]
    public void Create_Token_CarriesNoRoleOrPermissionClaims()
    {
        // Arrange / Act
        var (token, _) = tokenService.Create(Guid.NewGuid(), "someone@example.com");
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        // Assert
        Assert.NotEmpty(jwt.Claims);
        Assert.DoesNotContain(jwt.Claims, c => c.Type is "role" or "roles" or "permission" or "permissions" || c.Type == ClaimTypes.Role);
    }

    [Fact]
    public void Create_ExpirationDays_SetsExpiryFromTheServicesClock()
    {
        // Arrange
        Now = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);

        // Act
        var (_, expiresAtUtc) = tokenService.Create(Guid.NewGuid(), "someone@example.com");

        // Assert
        Assert.Equal(Now.AddDays(jwtSettings.ExpirationDays), expiresAtUtc);
    }

    [Fact]
    public void Create_TokenSignedWithAnotherKey_IsRejectedByValidation()
    {
        // Arrange
        var other = new TokenService(new JwtSettings
        {
            Issuer = jwtSettings.Issuer,
            Audience = jwtSettings.Audience,
            SigningKey = "a-different-signing-key-also-long-enough-0123456789",
            ExpirationDays = 1,
        }, dateService);
        var (token, _) = other.Create(Guid.NewGuid(), "someone@example.com");

        // Act / Assert
        Assert.ThrowsAny<SecurityTokenException>(() => new JwtSecurityTokenHandler().ValidateToken(token, Parameters(), out _));
    }
}
