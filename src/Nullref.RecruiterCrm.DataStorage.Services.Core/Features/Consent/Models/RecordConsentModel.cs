namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Models;

/// <summary>
/// Records that a prospect agreed to be contacted on one channel at one contact point. The wording they saw or were read is
/// required: consent without evidence of what was agreed to is not consent a regulator will accept.
/// </summary>
public class RecordConsentModel : AbstractValidatableModel, IModel
{
    public const int MaxWordingLength = 4000;

    [Required]
    public Guid ContactPointId { get; set; }

    [Required, EnumDataType(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; set; }

    [Required, EnumDataType(typeof(ConsentMethodConstants))]
    public ConsentMethodConstants Method { get; set; }

    [Required, AutoTrim]
    [MaxLength(MaxWordingLength)]
    public string WordingShown { get; set; } = string.Empty;

    [AutoTrim]
    [MaxLength(DbEntity.ConsentRecord.MaxLengthValues.EvidenceReference)]
    public string? EvidenceReference { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (Channel is not (ChannelConstants.Sms or ChannelConstants.Email))
            yield return new ValidationResult("Choose text message or email.", [nameof(Channel)]);

        if (Method == ConsentMethodConstants.Unknown)
            yield return new ValidationResult("Say how the consent was obtained.", [nameof(Method)]);
    }
}
