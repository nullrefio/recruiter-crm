namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;

/// <summary>
/// The prospect list filters. Every filter only narrows: the list always starts from the prospects the caller is allowed to
/// see, so filtering by another recruiter's id returns nothing rather than their prospects.
/// </summary>
public class ProspectListQueryModel : PagingCriteriaModel, IModel, IValidatableObject
{
    public List<ProspectStageConstants>? StageFilter { get; set; }

    public List<Guid>? OwnerFilter { get; set; }

    /// <summary>Two-letter state codes.</summary>
    public List<string>? StateFilter { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext ctx) => [];
}
