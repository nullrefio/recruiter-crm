namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Models;

public class ChangePasswordModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string NewPassword { get; set; } = string.Empty;

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        var problem = PasswordPolicy.Validate(NewPassword);
        if (problem is not null)
            yield return new ValidationResult(problem, [nameof(NewPassword)]);
    }
}
