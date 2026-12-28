namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;

/// <summary>Which page of a saved search's results to fetch.</summary>
public class SavedSearchRunModel : PagingCriteriaModel, IModel, IValidatableObject
{
    public SavedSearchRunModel()
    {
        PageSize = SourcingSearchQueryModel.DefaultPageSize;
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) => [];
}
