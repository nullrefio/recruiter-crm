using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Models;

/// <summary>The signed-in user: who they are, their role and the permissions the role grants right now.</summary>
[ReadOnly(true)]
public class CurrentUserModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid UserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.FirstName)]
    public string FirstName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.LastName)]
    public string LastName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    public string Email { get; internal set; } = string.Empty;

    [Required, EnumDataType(typeof(UserRoleConstants))]
    public UserRoleConstants Role { get; internal set; }

    public Guid? TeamId { get; internal set; }

    [MaxLength(DbEntity.Team.MaxLengthValues.Name)]
    public string? TeamName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.TimeZoneId)]
    public string TimeZoneId { get; internal set; } = string.Empty;

    public List<PermissionConstants> Permissions { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FirstName} {LastName}";
}
