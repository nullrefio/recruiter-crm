namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Models;

public class LoginModel : AbstractValidatableModel, IModel
{
    [Required, AutoTrim, EmailAddress]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string Password { get; set; } = string.Empty;
}
