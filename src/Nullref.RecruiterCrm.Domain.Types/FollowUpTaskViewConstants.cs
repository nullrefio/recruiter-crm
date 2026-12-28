namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Which slice of the follow-up list to show. A query filter only: it is never stored, so it carries no database constraint.
/// </summary>
public enum FollowUpTaskViewConstants
{
    /// <summary>Not set. Treated as <see cref="Open"/>.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set. Treated as open.")]
    Unknown = 0,

    /// <summary>Not done yet, whenever it is due.</summary>
    [Display(Name = "Open")]
    [Description("Not done yet, whenever it is due.")]
    Open = 1,

    /// <summary>Not done and due between the start and end of today in the caller's time zone.</summary>
    [Display(Name = "Due today")]
    [Description("Not done and due today in your time zone.")]
    DueToday = 2,

    /// <summary>Not done and due before the start of today in the caller's time zone.</summary>
    [Display(Name = "Overdue")]
    [Description("Not done and due before today in your time zone.")]
    Overdue = 3,

    /// <summary>Completed.</summary>
    [Display(Name = "Done")]
    [Description("Completed.")]
    Done = 4,

    /// <summary>Every task, done or not.</summary>
    [Display(Name = "All")]
    [Description("Every task, done or not.")]
    All = 5,
}
