using Nullref.Common.ModelBases.Exceptions;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Services;

public interface IAuthService
{
    /// <summary>Anonymous. Every failure (unknown email, wrong password, deactivated seat) is the same <see cref="UnauthorizedException"/>.</summary>
    [CommandMethod]
    Task<TokenResultModel> Login(LoginModel model);

    [QueryMethod]
    Task<CurrentUserModel> GetProfile();

    [CommandMethod]
    Task ChangePassword(ChangePasswordModel model);
}

/// <summary>
/// Local JWT sign-in for recruiter seats (standards.md section 21) and the signed-in user's own profile.
/// </summary>
/// <remarks>
/// <para>
/// A failed sign-in never says which part failed. An unknown email still pays for one password hash against a
/// throwaway value, so the response time does not tell a caller whether the address has a seat.
/// </para>
/// <para>
/// Not here: self-registration (there is none; seats are created by an admin, there is no user
/// management) and password reset by emailed token (there is no reset-token table in the schema).
/// </para>
/// </remarks>
[ScopedLifetime]
public class AuthService : ServiceBase, IAuthService
{
    /// <summary>Verified against when the email is unknown, so "no such user" costs the same as "wrong password".</summary>
    private static readonly Lazy<string> DummyHash = new(() => PasswordHasher.Hash("not-a-real-password-0"));

    private readonly ITokenService _tokenService;

    public AuthService(IServiceConfiguration serviceConfiguration, ITokenService tokenService)
        : base(serviceConfiguration)
    {
        _tokenService = tokenService.ThrowIfArgumentNull();
    }

    public async Task<TokenResultModel> Login(LoginModel model)
    {
        model.Validate();

        var email = Normalize(model.Email);

        var entity = await _context.AppUser
            .FirstOrDefaultAsync(x => x.Email == email);

        // The IsActive test is what keeps a deactivated seat out: it still has a password hash, and that hash must not open a session.
        var passwordMatches = PasswordHasher.Verify(model.Password, entity?.PasswordHash ?? DummyHash.Value);
        if (entity is null || !entity.IsActive || !passwordMatches)
            throw new UnauthorizedException();

        entity.LastLoginTimestamp = _dateService.CurrentDate;
        await _context.SaveChangesAsync();

        var (accessToken, expiresAtUtc) = _tokenService.Create(entity.Id, entity.Email);
        return new TokenResultModel
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiresAtUtc.ToLocalDateTime(),
            Role = entity.Role,
            UserId = entity.Id,
        };
    }

    public async Task<CurrentUserModel> GetProfile()
    {
        var userId = _userContextService.UserId;
        if (userId == Guid.Empty)
            throw new UnauthorizedException();

        return await _context.AppUser
            .AsNoTracking()
            .Include(x => x.Team)
            .Where(x => x.IsActive)
            .FirstOrDefaultAsync(x => x.Id == userId)
            .ThrowIfNotFoundAsync(nameof(_context.AppUser))
            .ReturnAsync(x => x.ToModel());
    }

    public async Task ChangePassword(ChangePasswordModel model)
    {
        model.Validate();

        var userId = _userContextService.UserId;
        if (userId == Guid.Empty)
            throw new UnauthorizedException();

        var entity = await _context.AppUser
            .Where(x => x.IsActive)
            .FirstOrDefaultAsync(x => x.Id == userId)
            .ThrowIfNotFoundAsync(nameof(_context.AppUser));

        // 401 would sign the user out in most clients, so a wrong current password is a validation failure on that field instead.
        if (!PasswordHasher.Verify(model.CurrentPassword, entity.PasswordHash))
            throw new RequestValidationException(nameof(ChangePasswordModel.CurrentPassword), "The current password is not correct.");

        entity.PasswordHash = PasswordHasher.Hash(model.NewPassword);
        await _context.SaveChangesAsync();
    }

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
