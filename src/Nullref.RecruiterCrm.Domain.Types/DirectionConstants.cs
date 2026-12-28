namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Which way an <see cref="Activity"/> or <see cref="Message"/> went.
/// </summary>
public enum DirectionConstants
{
    /// <summary>No direction, such as a note, or not set.</summary>
    [Display(Name = "Not applicable")]
    [Description("No direction, such as a note, or not set.")]
    Unknown = 0,

    /// <summary>From the recruiter to the prospect.</summary>
    [Display(Name = "Outbound")]
    [Description("From the recruiter to the prospect.")]
    Outbound = 1,

    /// <summary>From the prospect to the recruiter.</summary>
    [Display(Name = "Inbound")]
    [Description("From the prospect to the recruiter.")]
    Inbound = 2,
}
