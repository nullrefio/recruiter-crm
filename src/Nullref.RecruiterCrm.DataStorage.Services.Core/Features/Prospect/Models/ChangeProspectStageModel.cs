namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;

public class ChangeProspectStageModel : AbstractValidatableModel, IModel
{
    [Required, EnumDataType(typeof(ProspectStageConstants))]
    public ProspectStageConstants Stage { get; set; }

    /// <summary>Why. Kept on the do-not-contact suppression when the stage is Do not contact.</summary>
    [AutoTrim, MaxLength(DbEntity.Suppression.MaxLengthValues.Detail)]
    public string? Reason { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (Stage == ProspectStageConstants.Unknown)
            yield return new ValidationResult("Choose a stage.", [nameof(Stage)]);
    }
}
