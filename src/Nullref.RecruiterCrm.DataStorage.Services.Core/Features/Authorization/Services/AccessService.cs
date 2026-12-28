using Nullref.Common.ModelBases.Exceptions;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;

public interface IAccessService
{
    /// <summary>The caller's active seat. Throws <see cref="UnauthorizedException"/> when anonymous and <see cref="ForbiddenException"/> when the seat is missing or deactivated.</summary>
    Task<CallerSeat> GetCaller();

    /// <summary>The caller's seat, required to hold <paramref name="permission"/> (else <see cref="ForbiddenException"/>).</summary>
    Task<CallerSeat> Require(PermissionConstants permission);

    /// <summary>The caller's effective permissions, read from the database. Used by the controller permission filter.</summary>
    Task<IReadOnlyCollection<PermissionConstants>> GetPermissions();

    /// <summary>
    /// The prospects the caller may see: all of them with <see cref="PermissionConstants.ViewAllProspects"/>, the team's
    /// with <see cref="PermissionConstants.ViewTeamProspects"/> (own rows only when the caller has no team), otherwise
    /// only the caller's own. Reading and writing both start from this query; a filter from the client can only narrow it.
    /// </summary>
    IQueryable<DbEntity.Prospect> VisibleProspects(CallerSeat caller);

    /// <summary>
    /// Loads one prospect (tracked) from <see cref="VisibleProspects"/>. A prospect the caller may not see is
    /// indistinguishable from one that does not exist (<see cref="EntityNotFoundException"/>).
    /// </summary>
    Task<DbEntity.Prospect> LoadProspect(CallerSeat caller, Guid prospectId);

    /// <summary>The same, untracked, for reads.</summary>
    Task<DbEntity.Prospect> ReadProspect(CallerSeat caller, Guid prospectId);

    /// <summary>The roles and the permissions each holds. Admin screen; needs <see cref="PermissionConstants.ManageUsers"/>.</summary>
    [QueryMethod]
    Task<ListItemsModel<RolePermissionsModel>> GetRoles();
}

/// <summary>
/// Who the caller is and which rows they may touch. Every caller-scoped service starts here: the controller attribute
/// is only the first gate, the row scope below is the one that matters (standards.md section 21).
/// </summary>
/// <remarks>
/// <para>
/// Nothing is cached between calls. A seat is one primary-key read, and a cache on a scoped service would let a test
/// (or a long request) keep a stale role after <c>SignInAs</c> changes the caller.
/// </para>
/// <para>
/// This service reads <c>_userContextService.UserId</c>. It cannot serve the dispatcher or a webhook, which run with
/// no caller: those paths use caller-free services.
/// </para>
/// </remarks>
[ScopedLifetime]
public class AccessService : ServiceBase, IAccessService
{
    public AccessService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<CallerSeat> GetCaller()
    {
        var userId = _userContextService.UserId;
        if (userId == Guid.Empty)
            throw new UnauthorizedException();

        var seat = await _context.AppUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == userId);

        if (seat is null || !seat.IsActive)
            throw new ForbiddenException();

        return new CallerSeat(seat.Id, seat.Role, seat.TeamId, seat.TimeZoneId);
    }

    public async Task<CallerSeat> Require(PermissionConstants permission)
    {
        var caller = await GetCaller();
        if (!caller.Has(permission))
            throw new ForbiddenException();

        return caller;
    }

    public async Task<IReadOnlyCollection<PermissionConstants>> GetPermissions()
        => (await GetCaller()).Permissions;

    public IQueryable<DbEntity.Prospect> VisibleProspects(CallerSeat caller)
    {
        caller.ThrowIfArgumentNull();
        var userId = caller.UserId;

        if (caller.Has(PermissionConstants.ViewAllProspects))
            return _context.Prospect;

        if (caller.Has(PermissionConstants.ViewTeamProspects) && caller.TeamId is { } teamId)
            return _context.Prospect.Where(x => x.OwnerUserId == userId || x.OwnerUser.TeamId == teamId);

        return _context.Prospect.Where(x => x.OwnerUserId == userId);
    }

    public async Task<DbEntity.Prospect> LoadProspect(CallerSeat caller, Guid prospectId)
        => await VisibleProspects(caller)
            .FirstOrDefaultAsync(x => x.Id == prospectId)
            .ThrowIfNotFoundAsync(nameof(_context.Prospect));

    public async Task<DbEntity.Prospect> ReadProspect(CallerSeat caller, Guid prospectId)
        => await VisibleProspects(caller)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == prospectId)
            .ThrowIfNotFoundAsync(nameof(_context.Prospect));

    public async Task<ListItemsModel<RolePermissionsModel>> GetRoles()
    {
        await Require(PermissionConstants.ManageUsers);

        return Enum.GetValues<UserRoleConstants>()
            .Where(x => x != UserRoleConstants.Unknown)
            .Select(x => x.ToModel())
            .ToListModel();
    }
}
