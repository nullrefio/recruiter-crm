using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Models;

/// <summary>One entry on the global do-not-contact list.</summary>
[ReadOnly(true)]
public class SuppressionModel : AbstractValidatableModel, IModel
{
    [Required, Sortable(AppendLast = true, MappedField = nameof(DbEntity.Suppression.Id))]
    public Guid SuppressionId { get; internal set; }

    [Required, EnumDataType(typeof(ContactPointTypeConstants)), Sortable]
    public ContactPointTypeConstants Type { get; internal set; }

    /// <summary>The normalised email address or E.164 phone number.</summary>
    [Required, Searchable, Sortable(IsDefault = true)]
    [MaxLength(DbEntity.Suppression.MaxLengthValues.NormalizedValue)]
    public string NormalizedValue { get; internal set; } = string.Empty;

    [Required, EnumDataType(typeof(SuppressionReasonConstants)), Sortable]
    public SuppressionReasonConstants Reason { get; internal set; }

    [MaxLength(DbEntity.Suppression.MaxLengthValues.Detail)]
    public string? Detail { get; internal set; }

    public Guid? ProspectId { get; internal set; }

    /// <summary>Null when the system added it (STOP reply, unsubscribe link, bounce).</summary>
    public Guid? AddedByUserId { get; internal set; }

    [Required, LocalDateTimeRange]
    [Sortable(MappedField = nameof(DbEntity.Suppression.CreatedTimestamp))]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => NormalizedValue;
}
