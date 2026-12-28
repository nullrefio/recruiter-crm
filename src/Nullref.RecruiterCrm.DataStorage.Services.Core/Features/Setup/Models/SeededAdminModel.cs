using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Models;

[ReadOnly(true)]
public class SeededAdminModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid UserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    public string Email { get; internal set; } = string.Empty;
}
