namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// What a seat may do (decision D2). Read from the database on every request; never carried in the token.
/// </summary>
public enum UserRoleConstants
{
    /// <summary>Not set. Grants nothing.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set. Grants nothing.")]
    Unknown = 0,

    /// <summary>Everything, including users, teams and the kill switches.</summary>
    [Display(Name = "Admin")]
    [Description("Everything, including users, teams and the kill switches.")]
    Admin = 1,

    /// <summary>Sees the team's prospects and owns sequences and templates.</summary>
    [Display(Name = "Team lead")]
    [Description("Sees the team's prospects and owns sequences and templates.")]
    TeamLead = 2,

    /// <summary>Works own prospects.</summary>
    [Display(Name = "Recruiter")]
    [Description("Works own prospects.")]
    Recruiter = 3,

    /// <summary>Read-only.</summary>
    [Display(Name = "Viewer")]
    [Description("Read-only.")]
    Viewer = 4,
}
