namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Models;

/// <summary>The prospects to enrol in the sequence named in the route.</summary>
public class EnrollProspectsModel : AbstractValidatableModel, IModel
{
    /// <summary>At most this many prospects in one call.</summary>
    public const int MaxProspects = 200;

    public List<Guid> ProspectIds { get; set; } = [];

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (ProspectIds is null || ProspectIds.Count == 0)
            yield return new ValidationResult("Choose at least one prospect.", [nameof(ProspectIds)]);
        else if (ProspectIds.Count > MaxProspects)
            yield return new ValidationResult($"Enrol at most {MaxProspects} prospects at a time.", [nameof(ProspectIds)]);
    }
}
