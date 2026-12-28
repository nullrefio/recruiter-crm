namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Models;

/// <summary>
/// The follow-up list filters. The list always starts from the tasks on prospects the caller may see, so a filter can only
/// narrow it.
/// </summary>
/// <remarks>
/// With no <see cref="ProspectId"/> and no <see cref="AssignedUserId"/> the list is the caller's own tasks (the "today"
/// page). With a <see cref="ProspectId"/> it is every visible task on that prospect, whoever it is assigned to.
/// </remarks>
public class FollowUpTaskListQueryModel : PagingCriteriaModel, IModel, IValidatableObject
{
    /// <summary>Which slice. <see cref="FollowUpTaskViewConstants.Unknown"/> means open.</summary>
    [EnumDataType(typeof(FollowUpTaskViewConstants))]
    public FollowUpTaskViewConstants View { get; set; } = FollowUpTaskViewConstants.Open;

    public Guid? ProspectId { get; set; }

    public Guid? AssignedUserId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext ctx) => [];
}
