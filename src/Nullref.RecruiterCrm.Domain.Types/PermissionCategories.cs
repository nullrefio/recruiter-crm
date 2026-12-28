namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Groups <see cref="PermissionConstants"/> for display. A permission with no case here would silently land in
/// "Other", so a new value must add one.
/// </summary>
public static class PermissionCategories
{
    public const string Other = "Other";

    public static string GetCategoryForPermission(PermissionConstants permission)
    {
        return permission switch
        {
            PermissionConstants.ViewOwnProspects or PermissionConstants.ViewTeamProspects or PermissionConstants.ViewAllProspects or PermissionConstants.EditProspects or PermissionConstants.SourceProspects or PermissionConstants.HandOffProspects =>
                "Prospects",
            PermissionConstants.ManageConsent or PermissionConstants.ManageSuppression =>
                "Compliance",
            PermissionConstants.LogActivity or PermissionConstants.ManageFollowUps =>
                "Activity",
            PermissionConstants.ViewTemplates or PermissionConstants.ManageTemplates or PermissionConstants.ViewSequences or PermissionConstants.ManageSequences or PermissionConstants.EnrollProspects or PermissionConstants.SendMessages or PermissionConstants.ViewOutbox =>
                "Messaging",
            PermissionConstants.ManageUsers or PermissionConstants.ManageTeams or PermissionConstants.ManageSettings =>
                "Administration",
            _ => Other,
        };
    }
}
