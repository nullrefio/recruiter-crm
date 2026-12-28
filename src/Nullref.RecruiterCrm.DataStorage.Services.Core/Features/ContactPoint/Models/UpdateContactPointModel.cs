namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Models;

/// <summary>
/// What can change on a contact point. The value cannot: a different number is a different contact point, because consent
/// and suppression belong to the value. There is no delete either; mark a bad point inactive.
/// </summary>
public class UpdateContactPointModel : AbstractValidatableModel, IModel
{
    [Required, EnumDataType(typeof(ContactPointKindConstants))]
    public ContactPointKindConstants Kind { get; set; }

    [Required]
    public bool IsPrimary { get; set; }

    [Required]
    public bool IsActive { get; set; }

    [Required]
    public bool IsVerified { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (Kind == ContactPointKindConstants.Unknown)
            yield return new ValidationResult("Choose personal or practice.", [nameof(Kind)]);

        if (IsPrimary && !IsActive)
            yield return new ValidationResult("An inactive contact point cannot be the primary one.", [nameof(IsPrimary)]);
    }
}
