using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Services;

public interface IUserService
{
    /// <summary>The users the caller may see, filtered, searched and sorted (an owner or assignee picker, and names for display).</summary>
    [QueryMethod]
    Task<PaginatedResponseModel<UserModel>> Get(UserListQueryModel query);
}

/// <summary>
/// A read-only list of users, so the website can build an owner picker and a follow-up assignee list (step 13a; the API had only
/// <c>GET auth/me</c> before it).
/// </summary>
/// <remarks>
/// <para>
/// <b>Who sees whom.</b> A caller with <see cref="PermissionConstants.ManageUsers"/> (Admin) sees every user. Everyone else, whatever
/// the role (team lead, recruiter, viewer), sees <b>themselves and the members of their own team</b>, and nobody else: a user with no
/// team sees only themselves (a null team id must never match other users who have no team, the admin included). That is the narrowest
/// rule that still shows a recruiter their team lead and teammates' names. A filter from the client can only narrow it.
/// </para>
/// <para>
/// <b>Permission.</b> No new permission: every role that can sign in holds <see cref="PermissionConstants.ViewOwnProspects"/>, which is what
/// "any active seat" means elsewhere in this API. The scope above is the real rule; the permission is only the first gate.
/// </para>
/// <para>
/// Deactivated users are listed (with <c>IsActive = false</c>) so a prospect or follow-up they hold can still be shown by name; a picker
/// asks for <c>IsActive = true</c>. The model carries no password hash. There is no create, edit or deactivate: that is user management
/// (<see cref="PermissionConstants.ManageUsers"/>), not built.
/// </para>
/// </remarks>
[ScopedLifetime]
public class UserService : ServiceBase, IUserService
{
    private readonly IAccessService _accessService;

    public UserService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<UserModel>> Get(UserListQueryModel query)
    {
        query.Validate();

        var caller = await _accessService.Require(PermissionConstants.ViewOwnProspects);

        // TeamId is nullable, so this is written out rather than through WhereAnyMatch (which compares a Guid with a Guid).
        var teams = query.TeamFilter is { Count: > 0 } ? query.TeamFilter : null;

        return await Visible(caller)
            .AsNoTracking()
            .WithUserIncludes()
            .WhereAnyMatch(query.RoleFilter, x => x.Role)
            .WhereNotNull(teams, v => x => x.TeamId != null && v.Contains(x.TeamId.Value))
            .WhereNotNull(query.IsActive, v => x => x.IsActive == v)
            .WhereSearchCi(query.Search, x => x.FirstName, x => x.LastName, x => x.Email)
            .Mapper(query, x => x.ToModel())
            .ApplySort()
            .ToPagedModel();
    }

    /// <summary>Every user for an admin; otherwise the caller and the caller's own team. A caller with no team gets only themselves.</summary>
    private IQueryable<DbEntity.AppUser> Visible(CallerSeat caller)
    {
        if (caller.Has(PermissionConstants.ManageUsers))
            return _context.AppUser;

        var userId = caller.UserId;
        if (caller.TeamId is { } teamId)
            return _context.AppUser.Where(x => x.Id == userId || x.TeamId == teamId);

        return _context.AppUser.Where(x => x.Id == userId);
    }
}
