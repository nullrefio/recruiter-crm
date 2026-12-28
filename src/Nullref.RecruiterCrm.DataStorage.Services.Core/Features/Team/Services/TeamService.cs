using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Team.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Team.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Team.Services;

public interface ITeamService
{
    /// <summary>The teams the caller may see, by name. Not paged: there are a handful.</summary>
    [QueryMethod]
    Task<ListItemsModel<TeamModel>> Get();
}

/// <summary>
/// A read-only list of teams (step 13a), for a team filter and for showing a user's team.
/// </summary>
/// <remarks>
/// <b>Who sees which.</b> A caller with <see cref="PermissionConstants.ManageTeams"/> (Admin) sees every team, including inactive ones.
/// Everyone else sees <b>only their own team</b>, or an empty list when they have none. Same rule and the same first-gate permission
/// as <c>UserService</c> (<see cref="PermissionConstants.ViewOwnProspects"/>, which every signed-in role holds). The team lead's name is
/// included; no email, no member list. There is no create or edit: that is team management, not built.
/// </remarks>
[ScopedLifetime]
public class TeamService : ServiceBase, ITeamService
{
    private readonly IAccessService _accessService;

    public TeamService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<ListItemsModel<TeamModel>> Get()
    {
        var caller = await _accessService.Require(PermissionConstants.ViewOwnProspects);

        var teams = await Visible(caller)
            .AsNoTracking()
            .WithTeamIncludes()
            .OrderBy(x => x.Name)
            .ToListAsync();

        // One lookup for every lead's name, not one per team.
        var leadIds = teams.Where(x => x.LeadUserId != null).Select(x => x.LeadUserId!.Value).Distinct().ToList();
        var leadNames = leadIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await _context.AppUser
                .AsNoTracking()
                .Where(x => leadIds.Contains(x.Id))
                .Select(x => new { x.Id, x.FirstName, x.LastName })
                .ToListAsync())
            .ToDictionary(x => x.Id, x => $"{x.FirstName} {x.LastName}".Trim());

        return teams
            .Select(x => x.ToModel(x.LeadUserId is { } leadId ? leadNames.GetValueOrDefault(leadId) : null))
            .ToListModel();
    }

    /// <summary>Every team for an admin; otherwise the caller's own team, or none.</summary>
    private IQueryable<DbEntity.Team> Visible(CallerSeat caller)
    {
        if (caller.Has(PermissionConstants.ManageTeams))
            return _context.Team;

        if (caller.TeamId is { } teamId)
            return _context.Team.Where(x => x.Id == teamId);

        return _context.Team.Where(x => false);
    }
}
