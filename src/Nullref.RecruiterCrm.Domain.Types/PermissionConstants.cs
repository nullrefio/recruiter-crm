namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Something a seat may be allowed to do (standards section 21). Enforced at the controller with
/// <c>[HasPermission]</c> and again, for resource checks, in the service. Stored as its underlying
/// <c>int</c>: append, never renumber. Adding a value takes exactly an enum member here and a case in
/// <see cref="PermissionCategories.GetCategoryForPermission"/>; to relabel, change only Display/Description.
/// </summary>
public enum PermissionConstants
{
    /// <summary>Not set. Grants nothing.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set. Grants nothing.")]
    Unknown = 0,

    /// <summary>See the prospects you own.</summary>
    [Display(Name = "View own prospects")]
    [Description("See the prospects you own.")]
    ViewOwnProspects = 1,

    /// <summary>See the prospects owned by anyone on your team.</summary>
    [Display(Name = "View team prospects")]
    [Description("See the prospects owned by anyone on your team.")]
    ViewTeamProspects = 2,

    /// <summary>See every prospect.</summary>
    [Display(Name = "View all prospects")]
    [Description("See every prospect.")]
    ViewAllProspects = 3,

    /// <summary>Create and change prospects you may see.</summary>
    [Display(Name = "Edit prospects")]
    [Description("Create and change prospects you may see.")]
    EditProspects = 4,

    /// <summary>Search NpiData, save searches and add results as prospects.</summary>
    [Display(Name = "Source prospects")]
    [Description("Search NpiData, save searches and add results as prospects.")]
    SourceProspects = 5,

    /// <summary>Hand an interested prospect to HireHub.</summary>
    [Display(Name = "Hand off prospects")]
    [Description("Hand an interested prospect to HireHub.")]
    HandOffProspects = 6,

    /// <summary>Record and withdraw consent against a contact point.</summary>
    [Display(Name = "Manage consent")]
    [Description("Record and withdraw consent against a contact point.")]
    ManageConsent = 7,

    /// <summary>View, add and (with care) remove suppression entries.</summary>
    [Display(Name = "Manage suppression list")]
    [Description("View, add and (with care) remove suppression entries.")]
    ManageSuppression = 8,

    /// <summary>Log calls, notes and meetings.</summary>
    [Display(Name = "Log activity")]
    [Description("Log calls, notes and meetings.")]
    LogActivity = 9,

    /// <summary>Create, complete and reassign follow-up tasks.</summary>
    [Display(Name = "Manage follow-ups")]
    [Description("Create, complete and reassign follow-up tasks.")]
    ManageFollowUps = 10,

    /// <summary>See message templates.</summary>
    [Display(Name = "View templates")]
    [Description("See message templates.")]
    ViewTemplates = 11,

    /// <summary>Create and edit message templates.</summary>
    [Display(Name = "Manage templates")]
    [Description("Create and edit message templates.")]
    ManageTemplates = 12,

    /// <summary>See sequences and their enrolments.</summary>
    [Display(Name = "View sequences")]
    [Description("See sequences and their enrolments.")]
    ViewSequences = 13,

    /// <summary>Create and edit sequences and their steps.</summary>
    [Display(Name = "Manage sequences")]
    [Description("Create and edit sequences and their steps.")]
    ManageSequences = 14,

    /// <summary>Enrol prospects in, pause and remove them from sequences.</summary>
    [Display(Name = "Enrol prospects")]
    [Description("Enrol prospects in, pause and remove them from sequences.")]
    EnrollProspects = 15,

    /// <summary>Send a one-off message to a prospect.</summary>
    [Display(Name = "Send messages")]
    [Description("Send a one-off message to a prospect.")]
    SendMessages = 16,

    /// <summary>See what the log-only sender recorded.</summary>
    [Display(Name = "View outbox")]
    [Description("See what the log-only sender recorded.")]
    ViewOutbox = 17,

    /// <summary>Create, deactivate and change the role of users.</summary>
    [Display(Name = "Manage users")]
    [Description("Create, deactivate and change the role of users.")]
    ManageUsers = 18,

    /// <summary>Create teams and assign users to them.</summary>
    [Display(Name = "Manage teams")]
    [Description("Create teams and assign users to them.")]
    ManageTeams = 19,

    /// <summary>Change the SMS and email kill switches and other settings.</summary>
    [Display(Name = "Manage settings")]
    [Description("Change the SMS and email kill switches and other settings.")]
    ManageSettings = 20,
}
