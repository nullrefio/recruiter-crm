namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Where a <see cref="ContactPoint"/> came from.
/// </summary>
public enum ContactPointSourceConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>Typed in by a recruiter.</summary>
    [Display(Name = "Entered by recruiter")]
    [Description("Typed in by a recruiter.")]
    Entered = 1,

    /// <summary>Given by the prospect.</summary>
    [Display(Name = "Provided by prospect")]
    [Description("Given by the prospect.")]
    ProvidedByProspect = 2,

    /// <summary>From the NpiData practice record.</summary>
    [Display(Name = "NPPES")]
    [Description("From the NpiData practice record.")]
    Nppes = 3,

    /// <summary>From a file import.</summary>
    [Display(Name = "Import")]
    [Description("From a file import.")]
    Import = 4,
}
