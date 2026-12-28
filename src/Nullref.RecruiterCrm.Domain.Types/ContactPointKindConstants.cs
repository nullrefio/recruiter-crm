namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Whose line a <see cref="ContactPoint"/> is.
/// </summary>
public enum ContactPointKindConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>The prospect's own email or mobile. The only kind that may be texted.</summary>
    [Display(Name = "Personal")]
    [Description("The prospect's own email or mobile. The only kind that may be texted.")]
    Personal = 1,

    /// <summary>A practice or office line, such as an NPPES practice phone. Never texted (decision D6).</summary>
    [Display(Name = "Practice line")]
    [Description("A practice or office line, such as an NPPES practice phone. Never texted (decision D6).")]
    Practice = 2,
}
