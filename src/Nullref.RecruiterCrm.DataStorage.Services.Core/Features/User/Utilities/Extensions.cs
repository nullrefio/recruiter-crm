using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Utilities;

public static class Extensions
{
    /// <summary>The one include list for a user read: the team, for its name.</summary>
    public static IQueryable<DbEntity.AppUser> WithUserIncludes(this IQueryable<DbEntity.AppUser> query)
        => query.Include(x => x.Team);

    /// <summary>Copies only the fields <see cref="UserModel"/> declares. The password hash is never read into a model.</summary>
    public static UserModel ToModel(this DbEntity.AppUser item)
        => new()
        {
            UserId = item.Id,
            FirstName = item.FirstName,
            LastName = item.LastName,
            Email = item.Email,
            Role = item.Role,
            TeamId = item.TeamId,
            TeamName = item.Team?.Name,
            IsActive = item.IsActive,
        };
}
