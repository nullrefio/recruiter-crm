namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Models;

/// <summary>
/// The enrolment list filters. The list starts from the enrolments of prospects the caller may see, so a filter can only
/// narrow it.
/// </summary>
public class EnrollmentListQueryModel : PagingCriteriaModel, IModel, IValidatableObject
{
    public Guid? SequenceId { get; set; }

    public Guid? ProspectId { get; set; }

    public List<EnrollmentStatusConstants>? StatusFilter { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext ctx) => [];
}
