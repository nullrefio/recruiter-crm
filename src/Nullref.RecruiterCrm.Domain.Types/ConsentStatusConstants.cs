namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// The state of a <see cref="ConsentRecord"/>.
/// </summary>
public enum ConsentStatusConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>The prospect agreed. Sendable until withdrawn.</summary>
    [Display(Name = "Granted")]
    [Description("The prospect agreed. Sendable until withdrawn.")]
    Granted = 1,

    /// <summary>The prospect withdrew consent (for example by replying STOP).</summary>
    [Display(Name = "Withdrawn")]
    [Description("The prospect withdrew consent (for example by replying STOP).")]
    Withdrawn = 2,

    /// <summary>Requested but not yet confirmed. Not sendable.</summary>
    [Display(Name = "Pending")]
    [Description("Requested but not yet confirmed. Not sendable.")]
    Pending = 3,
}
