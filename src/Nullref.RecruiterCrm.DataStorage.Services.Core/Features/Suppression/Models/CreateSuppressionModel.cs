namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Models;

/// <summary>
/// Adds an email address or phone number to the do-not-contact list by hand. The reasons a person can choose are the ones
/// a person can know: they said stop, they unsubscribed, they complained, or an admin decided. Bounces are recorded by the
/// system, not typed in.
/// </summary>
public class CreateSuppressionModel : AbstractValidatableModel, IModel
{
    [Required, EnumDataType(typeof(ContactPointTypeConstants))]
    public ContactPointTypeConstants Type { get; set; }

    [Required, AutoTrim]
    [MaxLength(DbEntity.Suppression.MaxLengthValues.NormalizedValue)]
    public string Value { get; set; } = string.Empty;

    [Required, EnumDataType(typeof(SuppressionReasonConstants))]
    public SuppressionReasonConstants Reason { get; set; } = SuppressionReasonConstants.Manual;

    [AutoTrim]
    [MaxLength(DbEntity.Suppression.MaxLengthValues.Detail)]
    public string? Detail { get; set; }

    /// <summary>The prospect it was raised against, if any (for the record only; the suppression applies to the value everywhere).</summary>
    public Guid? ProspectId { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (Type == ContactPointTypeConstants.Unknown)
            yield return new ValidationResult("Choose email or phone.", [nameof(Type)]);

        if (Reason is not (SuppressionReasonConstants.Manual or SuppressionReasonConstants.OptOut
            or SuppressionReasonConstants.Unsubscribed or SuppressionReasonConstants.Complaint))
            yield return new ValidationResult("Choose manual, opted out, unsubscribed or complaint.", [nameof(Reason)]);
    }
}
