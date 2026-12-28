namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Models;

public class SuppressionListQueryModel : PagingCriteriaModel, IModel, IValidatableObject
{
    public List<ContactPointTypeConstants>? TypeFilter { get; set; }

    public List<SuppressionReasonConstants>? ReasonFilter { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext ctx) => [];
}
