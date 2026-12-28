namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Models;

public class SeedFirstAdminModel : AbstractValidatableModel, IModel
{
    [Required, AutoTrim]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.FirstName)]
    public string FirstName { get; set; } = string.Empty;

    [Required, AutoTrim]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.LastName)]
    public string LastName { get; set; } = string.Empty;

    [Required, AutoTrim, EmailAddress]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string Password { get; set; } = string.Empty;

    /// <summary>IANA zone id; the seat's own zone, not a prospect's. Null keeps the entity default.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.TimeZoneId)]
    public string? TimeZoneId { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        var problem = PasswordPolicy.Validate(Password);
        if (problem is not null)
            yield return new ValidationResult(problem, [nameof(Password)]);

        if (!string.IsNullOrWhiteSpace(TimeZoneId) && NodaTime.DateTimeZoneProviders.Tzdb.GetZoneOrNull(TimeZoneId) is null)
            yield return new ValidationResult("That is not a known IANA time zone id.", [nameof(TimeZoneId)]);
    }
}
