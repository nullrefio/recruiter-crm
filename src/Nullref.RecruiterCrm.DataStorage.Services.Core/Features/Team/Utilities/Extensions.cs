using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Team.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Team.Utilities;

public static class Extensions
{
    /// <summary>The one include list for a team read: its users, for the member count.</summary>
    public static IQueryable<DbEntity.Team> WithTeamIncludes(this IQueryable<DbEntity.Team> query)
        => query.Include(x => x.AppUserList);

    /// <param name="item">A team loaded with <see cref="WithTeamIncludes"/>.</param>
    /// <param name="leadName">The lead's name from a batch lookup, or null.</param>
    public static TeamModel ToModel(this DbEntity.Team item, string? leadName)
        => new()
        {
            TeamId = item.Id,
            Name = item.Name,
            LeadUserId = item.LeadUserId,
            LeadName = leadName,
            IsActive = item.IsActive,
            MemberCount = item.AppUserList.Count(x => x.IsActive),
        };
}
