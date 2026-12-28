using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Services;

public interface ISetupService
{
    /// <summary>
    /// Creates the first <see cref="UserRoleConstants.Admin"/> when, and only when, there are no users at all.
    /// Deliberately not a <c>[CommandMethod]</c>: it is called by an operator tool or a test, not exposed on the API.
    /// </summary>
    Task<SeededAdminModel> SeedFirstAdmin(SeedFirstAdminModel model);
}

/// <summary>
/// First-run seeding of the founding admin. A service guarded by an "is empty" check, not a migration or an
/// <c>HasData</c> row (standards.md appendix A: no permission rows or seed in migrations, no seeding from API startup).
/// </summary>
/// <remarks>
/// <para>
/// There is no caller yet (nobody can sign in), so this service does not read <c>_userContextService</c>. Its only
/// protection is the guard: once any user exists it refuses with a conflict, so it is harmless to leave callable.
/// </para>
/// <para>
/// The guard is a read followed by a write in one request; two simultaneous first-run calls could each pass it. The
/// unique email index only stops the same address twice. Acceptable for a first-run tool, and the reason this is not
/// exposed as an endpoint.
/// </para>
/// </remarks>
[ScopedLifetime]
public class SetupService : ServiceBase, ISetupService
{
    public SetupService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<SeededAdminModel> SeedFirstAdmin(SeedFirstAdminModel model)
    {
        model.Validate();

        await _context.AppUser
            .AsNoTracking()
            .AnyAsync()
            .ThrowIfExistsAsync("Users already exist, so the first administrator cannot be seeded again.");

        var entity = new DbEntity.AppUser
        {
            FirstName = model.FirstName,
            LastName = model.LastName,
            Email = model.Email.Trim().ToLowerInvariant(),
            PasswordHash = PasswordHasher.Hash(model.Password),
            Role = UserRoleConstants.Admin,
            IsActive = true,
        };
        if (!string.IsNullOrWhiteSpace(model.TimeZoneId))
            entity.TimeZoneId = model.TimeZoneId;

        _context.AppUser.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel();
    }
}
