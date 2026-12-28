namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Why a <see cref="Suppression"/> exists.
/// </summary>
public enum SuppressionReasonConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>A STOP-style reply.</summary>
    [Display(Name = "Opted out")]
    [Description("A STOP-style reply.")]
    OptOut = 1,

    /// <summary>Used the unsubscribe link in an email.</summary>
    [Display(Name = "Unsubscribed")]
    [Description("Used the unsubscribe link in an email.")]
    Unsubscribed = 2,

    /// <summary>A hard bounce or invalid number.</summary>
    [Display(Name = "Bounced")]
    [Description("A hard bounce or invalid number.")]
    Bounced = 3,

    /// <summary>A spam complaint.</summary>
    [Display(Name = "Complaint")]
    [Description("A spam complaint.")]
    Complaint = 4,

    /// <summary>Added by a recruiter or admin.</summary>
    [Display(Name = "Manual")]
    [Description("Added by a recruiter or admin.")]
    Manual = 5,
}
