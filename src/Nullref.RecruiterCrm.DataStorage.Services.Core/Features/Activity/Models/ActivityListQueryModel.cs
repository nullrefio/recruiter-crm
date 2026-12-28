namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Models;

/// <summary>The timeline filters. Newest first unless the caller sorts otherwise.</summary>
public class ActivityListQueryModel : PagingCriteriaModel, IModel, IValidatableObject
{
    public ActivityListQueryModel()
    {
        PageSize = 25;
    }

    public List<ActivityTypeConstants>? TypeFilter { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext ctx) => [];
}
