using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Services;

public interface ITokenService
{
    (string AccessToken, DateTime ExpiresAtUtc) Create(Guid userId, string email);
}

/// <summary>
/// Issues locally-signed JWTs (HMAC-SHA256 from <see cref="JwtSettings"/>); no third-party identity provider is
/// involved. The JwtBearer middleware in <c>Nullref.RecruiterCrm.WebsiteApi</c> verifies them with the same settings
/// and a 1-minute clock skew (standards.md section 21).
/// </summary>
/// <remarks>
/// The token carries <c>NameIdentifier</c> (the user id) and <c>Email</c> only. It carries no role and no permissions:
/// every request re-reads them from the user's row, so a stale token can never carry stale authority.
/// </remarks>
[ScopedLifetime]
public class TokenService : ITokenService
{
    private readonly JwtSettings _settings;
    private readonly IDateService _dateService;

    public TokenService(JwtSettings settings, IDateService dateService)
    {
        _settings = settings.ThrowIfArgumentNull();
        _dateService = dateService.ThrowIfArgumentNull();
    }

    public (string AccessToken, DateTime ExpiresAtUtc) Create(Guid userId, string email)
    {
        var now = _dateService.CurrentDate;
        var expiresAtUtc = now.AddDays(_settings.ExpirationDays <= 0 ? 30 : _settings.ExpirationDays);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAtUtc);
    }
}
