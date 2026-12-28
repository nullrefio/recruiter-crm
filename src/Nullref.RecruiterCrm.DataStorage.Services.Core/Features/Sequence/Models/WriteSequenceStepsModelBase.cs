namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;

/// <summary>A list of steps, shared by create and replace.</summary>
public abstract class WriteSequenceStepsModelBase : AbstractValidatableModel, IModel
{
    public const int MaxSteps = 10;

    /// <summary>In step order. One to <see cref="MaxSteps"/> steps.</summary>
    public List<WriteSequenceStepModel> Steps { get; set; } = [];

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (Steps is null || Steps.Count == 0)
            yield return new ValidationResult("A sequence needs at least one step.", [nameof(Steps)]);
        else if (Steps.Count > MaxSteps)
            yield return new ValidationResult($"A sequence can have at most {MaxSteps} steps.", [nameof(Steps)]);
    }
}
