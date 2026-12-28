namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Models;

/// <summary>
/// Adds an email address or phone number to a prospect. The value is normalised on the way in; a value that cannot be
/// normalised (a phone that is not a plausible number, an email without a domain) is refused rather than stored.
/// </summary>
public class CreateContactPointModel : AbstractValidatableModel, IModel
{
    [Required, EnumDataType(typeof(ContactPointTypeConstants))]
    public ContactPointTypeConstants Type { get; set; }

    [Required, EnumDataType(typeof(ContactPointKindConstants))]
    public ContactPointKindConstants Kind { get; set; } = ContactPointKindConstants.Personal;

    [Required, AutoTrim]
    [MaxLength(DbEntity.ContactPoint.MaxLengthValues.EnteredValue)]
    public string Value { get; set; } = string.Empty;

    /// <summary>Where it came from. Only the two a person can choose: typed by the recruiter, or given by the prospect.</summary>
    [Required, EnumDataType(typeof(ContactPointSourceConstants))]
    public ContactPointSourceConstants Source { get; set; } = ContactPointSourceConstants.Entered;

    /// <summary>Make this the prospect's primary point of its type. The first point of a type becomes primary regardless.</summary>
    [Required]
    public bool IsPrimary { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (Type == ContactPointTypeConstants.Unknown)
            yield return new ValidationResult("Choose email or phone.", [nameof(Type)]);

        if (Kind == ContactPointKindConstants.Unknown)
            yield return new ValidationResult("Choose personal or practice.", [nameof(Kind)]);

        if (Source is not (ContactPointSourceConstants.Entered or ContactPointSourceConstants.ProvidedByProspect))
            yield return new ValidationResult("The source must be entered by a recruiter or provided by the prospect.", [nameof(Source)]);
    }
}
