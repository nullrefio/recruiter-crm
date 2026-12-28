namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;

/// <summary>
/// The calling user as the database says they are right now: an <b>active</b> <c>app_user</c> row. Roles and
/// permissions are read from the row on every request and never from the token (standards.md section 21), so
/// deactivating a seat or changing a role takes effect at once.
/// </summary>
/// <remarks>
/// An immutable value type with no injected dependencies, so a positional record is fine (standards.md section 8).
/// </remarks>
public sealed record CallerSeat(Guid UserId, UserRoleConstants Role, Guid? TeamId, string TimeZoneId)
{
    public IReadOnlyCollection<PermissionConstants> Permissions => RolePermissions.For(Role);

    public bool Has(PermissionConstants permission) => RolePermissions.Has(Role, permission);
}
