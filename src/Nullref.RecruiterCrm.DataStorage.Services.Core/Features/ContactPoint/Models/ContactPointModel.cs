using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Models;

/// <summary>An email address or phone number of a prospect, as shown to a recruiter.</summary>
[ReadOnly(true)]
public class ContactPointModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ContactPointId { get; internal set; }

    [Required]
    public Guid ProspectId { get; internal set; }

    [Required, EnumDataType(typeof(ContactPointTypeConstants))]
    public ContactPointTypeConstants Type { get; internal set; }

    [Required, EnumDataType(typeof(ContactPointKindConstants))]
    public ContactPointKindConstants Kind { get; internal set; }

    /// <summary>The normalised value (lower-case email, E.164 phone).</summary>
    [Required]
    [MaxLength(DbEntity.ContactPoint.MaxLengthValues.Value)]
    public string Value { get; internal set; } = string.Empty;

    /// <summary>The value as it was typed, for display.</summary>
    [MaxLength(DbEntity.ContactPoint.MaxLengthValues.EnteredValue)]
    public string? EnteredValue { get; internal set; }

    [Required, EnumDataType(typeof(ContactPointSourceConstants))]
    public ContactPointSourceConstants Source { get; internal set; }

    [Required]
    public bool IsVerified { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? VerifiedTimestamp { get; internal set; }

    [Required]
    public bool IsPrimary { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }

    /// <summary>True when this value is on the global suppression list, whoever put it there. A suppressed point is never contacted.</summary>
    [Required]
    public bool IsSuppressed { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Value;
}
