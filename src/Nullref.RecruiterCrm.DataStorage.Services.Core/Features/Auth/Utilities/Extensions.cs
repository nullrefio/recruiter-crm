using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Utilities;

public static class Extensions
{
    /// <summary>Needs <c>Team</c> included when the user has one.</summary>
    public static CurrentUserModel ToModel(this DbEntity.AppUser item)
        => new()
        {
            UserId = item.Id,
            FirstName = item.FirstName,
            LastName = item.LastName,
            Email = item.Email,
            Role = item.Role,
            TeamId = item.TeamId,
            TeamName = item.Team?.Name,
            TimeZoneId = item.TimeZoneId,
            Permissions = RolePermissions.For(item.Role).OrderBy(x => (int)x).ToList(),
        };
}
