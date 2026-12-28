using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Models;

/// <summary>
/// A user as another user sees them: enough to show a name, pick an owner or an assignee, and show a role. There is no password
/// hash, token, time zone or last-login time here, on purpose.
/// </summary>
[ReadOnly(true)]
public class UserModel : AbstractValidatableModel, IModel
{
    [Required, Sortable(AppendLast = true, MappedField = nameof(DbEntity.AppUser.Id))]
    public Guid UserId { get; internal set; }

    [Required, Searchable, Sortable]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.FirstName)]
    public string FirstName { get; internal set; } = string.Empty;

    [Required, Searchable, Sortable(IsDefault = true)]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.LastName)]
    public string LastName { get; internal set; } = string.Empty;

    [Required, Searchable, Sortable]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    public string Email { get; internal set; } = string.Empty;

    [Required, EnumDataType(typeof(UserRoleConstants)), Sortable]
    public UserRoleConstants Role { get; internal set; }

    public Guid? TeamId { get; internal set; }

    /// <summary>Null when the user is on no team.</summary>
    [MaxLength(DbEntity.Team.MaxLengthValues.Name)]
    public string? TeamName { get; internal set; }

    /// <summary>False for a deactivated seat. Such a user still appears, so a prospect or activity they own can be shown by name.</summary>
    [Required, Sortable]
    public bool IsActive { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FirstName} {LastName}";
}
