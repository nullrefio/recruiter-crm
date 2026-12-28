using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;

public static class Extensions
{
    public static RolePermissionsModel ToModel(this UserRoleConstants role)
        => new()
        {
            Role = role,
            Permissions = RolePermissions.For(role).OrderBy(x => (int)x).ToList(),
        };
}
