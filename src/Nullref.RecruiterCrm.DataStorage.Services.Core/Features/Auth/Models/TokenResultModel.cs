using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Models;

/// <summary>What a successful sign-in returns: the bearer token, when it dies, and who it is.</summary>
/// <remarks>
/// The role is informational for the UI. The API never trusts it: the role and permissions are read from the
/// database on every request (standards.md section 21).
/// </remarks>
[ReadOnly(true)]
public class TokenResultModel : AbstractValidatableModel, IModel
{
    /// <summary>Caps for values this model composes rather than copies from a column.</summary>
    public readonly struct MaxLengthValues
    {
        public const int AccessToken = 4096;
    }

    [Required]
    [MaxLength(MaxLengthValues.AccessToken)]
    public string AccessToken { get; internal set; } = string.Empty;

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime ExpiresAtUtc { get; internal set; }

    [Required, EnumDataType(typeof(UserRoleConstants))]
    public UserRoleConstants Role { get; internal set; }

    [Required]
    public Guid UserId { get; internal set; }
}
