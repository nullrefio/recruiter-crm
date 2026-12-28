namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Models;

/// <summary>
/// The user list filters. Every filter only narrows: the list always starts from the users the caller is allowed to see
/// (see <c>UserService</c>), so filtering by another team's id returns nothing rather than that team's members.
/// </summary>
public class UserListQueryModel : PagingCriteriaModel, IModel, IValidatableObject
{
    public UserListQueryModel()
    {
        PageSize = 50;
    }

    public List<UserRoleConstants>? RoleFilter { get; set; }

    public List<Guid>? TeamFilter { get; set; }

    /// <summary>True for active seats only (an owner or assignee picker), false for deactivated ones only, null for both.</summary>
    public bool? IsActive { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext ctx) => [];
}
