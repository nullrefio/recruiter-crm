namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;

/// <summary>
/// Which <see cref="PermissionConstants"/> each <see cref="UserRoleConstants"/> holds (decision D2, refined
/// in <c>src/AGENTS.md</c>). The one place the mapping lives: the controller attribute and the resource checks in
/// the services both read it through <c>IAccessService</c>, so they cannot disagree.
/// </summary>
/// <remarks>
/// A permission says what kind of thing a caller may do. It does not say to which rows: the row scope (own
/// prospects, the team's, all) comes from which of <see cref="PermissionConstants.ViewOwnProspects"/>,
/// <see cref="PermissionConstants.ViewTeamProspects"/> and <see cref="PermissionConstants.ViewAllProspects"/> the
/// caller holds, and is applied by <c>IAccessService.VisibleProspects</c>.
/// </remarks>
public static class RolePermissions
{
    private static readonly PermissionConstants[] RecruiterSet =
    [
        PermissionConstants.ViewOwnProspects,
        PermissionConstants.EditProspects,
        PermissionConstants.SourceProspects,
        PermissionConstants.HandOffProspects,
        PermissionConstants.ManageConsent,
        PermissionConstants.LogActivity,
        PermissionConstants.ManageFollowUps,
        PermissionConstants.ViewTemplates,
        PermissionConstants.ViewSequences,
        PermissionConstants.EnrollProspects,
    ];

    private static readonly PermissionConstants[] TeamLeadSet =
    [
        .. RecruiterSet,
        PermissionConstants.ViewTeamProspects,
        PermissionConstants.ManageTemplates,
        PermissionConstants.ManageSequences,
        PermissionConstants.ViewOutbox,
    ];

    // Read-only on what the role's scope can see: the same scope as a recruiter (own rows), no write permission.
    private static readonly PermissionConstants[] ViewerSet =
    [
        PermissionConstants.ViewOwnProspects,
        PermissionConstants.ViewTemplates,
        PermissionConstants.ViewSequences,
        PermissionConstants.ViewOutbox,
    ];

    private static readonly PermissionConstants[] AdminSet =
        Enum.GetValues<PermissionConstants>().Where(x => x != PermissionConstants.Unknown).ToArray();

    /// <summary>The permissions a role holds. <see cref="UserRoleConstants.Unknown"/> (and any undefined value) holds none.</summary>
    public static IReadOnlyCollection<PermissionConstants> For(UserRoleConstants role)
        => role switch
        {
            UserRoleConstants.Admin => AdminSet,
            UserRoleConstants.TeamLead => TeamLeadSet,
            UserRoleConstants.Recruiter => RecruiterSet,
            UserRoleConstants.Viewer => ViewerSet,
            _ => [],
        };

    public static bool Has(UserRoleConstants role, PermissionConstants permission)
        => For(role).Contains(permission);
}
