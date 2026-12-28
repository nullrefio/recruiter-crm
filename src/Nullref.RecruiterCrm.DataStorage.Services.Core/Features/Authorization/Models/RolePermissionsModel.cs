using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Models;

/// <summary>One role and the permissions it holds, for the admin screen.</summary>
[ReadOnly(true)]
public class RolePermissionsModel : AbstractValidatableModel, IModel
{
    [Required, EnumDataType(typeof(UserRoleConstants))]
    public UserRoleConstants Role { get; internal set; }

    public List<PermissionConstants> Permissions { get; internal set; } = [];
}
