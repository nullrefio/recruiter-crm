namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Whether a <see cref="ContactPoint"/> (or a <see cref="Suppression"/>) is an email address or a phone number.
/// </summary>
public enum ContactPointTypeConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>An email address.</summary>
    [Display(Name = "Email")]
    [Description("An email address.")]
    Email = 1,

    /// <summary>A phone number, stored in E.164.</summary>
    [Display(Name = "Phone")]
    [Description("A phone number, stored in E.164.")]
    Phone = 2,
}
