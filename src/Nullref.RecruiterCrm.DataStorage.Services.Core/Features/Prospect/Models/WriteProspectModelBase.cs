namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;

/// <summary>
/// The fields a recruiter can type on a prospect, shared by create and update. The stage, owner and NPI are not editable
/// here: the stage has its own action (with rules), the owner changes by reassigning, and the NPI identifies the
/// clinician in NpiData and is set only when the prospect is created.
/// </summary>
public abstract class WriteProspectModelBase : AbstractValidatableModel
{
    public const int MaxNotesLength = 4000;

    [Required, AutoTrim]
    [MaxLength(DbEntity.Prospect.MaxLengthValues.FirstName)]
    public string FirstName { get; set; } = string.Empty;

    [Required, AutoTrim]
    [MaxLength(DbEntity.Prospect.MaxLengthValues.LastName)]
    public string LastName { get; set; } = string.Empty;

    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.TaxonomyCode)]
    public string? TaxonomyCode { get; set; }

    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.Profession)]
    public string? Profession { get; set; }

    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.Specialty)]
    public string? Specialty { get; set; }

    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.City)]
    public string? City { get; set; }

    /// <summary>Two-letter state code; stored in upper case.</summary>
    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.StateCode), RegularExpression("^[A-Za-z]{2}$", ErrorMessage = "Use the two-letter state code.")]
    public string? StateCode { get; set; }

    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.PostalCode)]
    public string? PostalCode { get; set; }

    /// <summary>
    /// IANA zone id such as <c>America/Chicago</c>. When left empty it is worked out from the state if the state lies in one
    /// zone; otherwise it stays unknown and SMS is withheld.
    /// </summary>
    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.TimeZoneId)]
    public string? TimeZoneId { get; set; }

    public Guid? BrandId { get; set; }

    [AutoTrim, MaxLength(MaxNotesLength)]
    public string? Notes { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (!string.IsNullOrWhiteSpace(TimeZoneId) && !UsTimeZones.IsKnown(TimeZoneId))
            yield return new ValidationResult("That is not a time zone id (for example America/Chicago).", [nameof(TimeZoneId)]);
    }
}
