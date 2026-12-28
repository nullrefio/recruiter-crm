namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// The state of an <see cref="Enrollment"/>.
/// </summary>
/// <remarks>
/// <see cref="Active"/> (1) is baked into the filter of the partial unique index on <c>enrollment</c>; do not renumber it.
/// </remarks>
public enum EnrollmentStatusConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>The dispatcher will send the next step when due.</summary>
    [Display(Name = "Active")]
    [Description("The dispatcher will send the next step when due.")]
    Active = 1,

    /// <summary>Held by a recruiter. Not dispatched.</summary>
    [Display(Name = "Paused")]
    [Description("Held by a recruiter. Not dispatched.")]
    Paused = 2,

    /// <summary>Every step was sent.</summary>
    [Display(Name = "Completed")]
    [Description("Every step was sent.")]
    Completed = 3,

    /// <summary>The prospect replied, so the sequence stopped and a follow-up was created.</summary>
    [Display(Name = "Stopped by reply")]
    [Description("The prospect replied, so the sequence stopped and a follow-up was created.")]
    StoppedByReply = 4,

    /// <summary>The prospect opted out (STOP or unsubscribe).</summary>
    [Display(Name = "Stopped by opt-out")]
    [Description("The prospect opted out (STOP or unsubscribe).")]
    StoppedByOptOut = 5,
}
